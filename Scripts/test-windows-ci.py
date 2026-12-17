"""Dispatch the Windows workflow from WSL and download only its desktop evidence."""
import io
import json
import re
import subprocess
import sys
import time
import uuid
import zipfile
from pathlib import Path
from urllib.error import HTTPError
from urllib.parse import quote, urlencode
from urllib.request import Request, urlopen

branch, sha = sys.argv[1:]
remote = subprocess.check_output(["git", "remote", "get-url", "origin"], text=True).strip()
match = re.fullmatch(r"(?:git@github\.com:|(?:ssh://git@|https://)github\.com/)([\w.-]+/[\w.-]+?)(?:\.git)?", remote)
if not match:
    sys.exit("Expected a github.com origin.")
repo = match[1]
credential = subprocess.check_output(["gh", "auth", "token", "--hostname", "github.com"], text=True).strip()


def request(path, data=None, *, binary=False):
    url = f"https://api.github.com/repos/{repo}/{path}"
    req = Request(url, data=None if data is None else json.dumps(data).encode(),
                  headers={"Content-Type": "application/json", "User-Agent": "Dayweft-checks", "Cache-Control": "no-cache"})
    # Never forward authorization to artifact storage on a redirect.
    req.add_unredirected_header("Authorization", "Bearer " + credential)
    for delay in (1, 2, 4, None):
        try:
            with urlopen(req, timeout=30) as response:
                content = response.read(10_000_001)
                if len(content) > 10_000_000:
                    sys.exit("Unexpectedly large Actions response.")
                return content if binary else json.loads(content or b"{}")
        except OSError as error:
            if isinstance(error, HTTPError) and error.code < 500:
                sys.exit(f"GitHub returned HTTP {error.code} for {path}. Check Actions access.")
            # A lost POST response could already have created the requested run.
            if data is not None:
                print("Dispatch response unavailable. Checking for the run.", flush=True)
                return {}
            if delay is None:
                sys.exit(f"Could not read {path} after retries.")
            time.sleep(delay)


def fetch_evidence(run):
    artifacts = request(f"actions/runs/{run}/artifacts")["artifacts"]
    proof = next((a for a in artifacts if a["name"] == "Dayweft-desktop-proof"), None)
    if not proof:
        return False
    data = request(f"actions/artifacts/{proof['id']}/zip", binary=True)
    dest = Path(".build/desktop-proof") / str(run)
    dest.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        for entry in archive.infolist():
            if entry.filename not in (
                "desktop-proof/vision-build.png", "desktop-proof/vision-private.png",
                "desktop-proof/vision-flights.png", "desktop-proof/vision-vague.png",
                "desktop-proof/vision-input.png", "desktop-proof/vision-matches.png",
                "desktop-proof/vision-memory.png",
                "desktop-proof/qwen-build.png", "desktop-proof/qwen-blocked.png", "desktop-proof/qwen-flights.png",
                "desktop-test.log", "desktop-proof/demo.png", "desktop-proof/recall.png",
                "desktop-proof/projects.png", "desktop-proof/memory.png",
                "desktop-proof/checkpoint.png", "desktop-proof/topic.png", "desktop-proof/resume.png",
                "desktop-proof/consent.png", "desktop-proof/before-search.png",
                "desktop-proof/editor.png", "desktop-proof/revision.png", "desktop-proof/erased.png",
            ):
                continue
            if entry.file_size > 5_000_000:
                sys.exit("Unexpectedly large evidence file.")
            (dest / Path(entry.filename).name).write_bytes(archive.read(entry))
    print(f"Desktop evidence saved to {dest}")
    log_file = dest / "desktop-test.log"
    if not log_file.exists():
        return False
    log = log_file.read_text(encoding="utf-8-sig")
    print(log)
    return "PASS Desktop flow complete" in log.splitlines()


if request("git/ref/heads/" + quote(branch, safe="/"))["object"]["sha"] != sha:
    sys.exit("Push the current branch before requesting CI. No workflow dispatched.")
key = str(uuid.uuid4())
print(f"Dispatching {repo} at {sha} ({key})", flush=True)
workflow = "actions/workflows/windows.yml"
request(workflow + "/dispatches", {"ref": branch, "inputs": {"test_id": key}})
query = urlencode({"branch": branch, "head_sha": sha, "event": "workflow_dispatch"})
for attempt in range(30):
    runs = request(workflow + "/runs?" + query)["workflow_runs"]
    run = next((r["id"] for r in runs if r["display_title"] == "Windows " + key and r["head_sha"] == sha), None)
    if run:
        break
    time.sleep(4)
else:
    sys.exit(f"Could not locate dispatch {key} at {sha}.")
print(f"https://github.com/{repo}/actions/runs/{run}", flush=True)
previous = None
for attempt in range(180):
    info = request(f"actions/runs/{run}")
    if info["status"] == "completed":
        passed = fetch_evidence(run)
        if info["conclusion"] != "success" or not passed:
            sys.exit(f"Windows workflow concluded {info['conclusion']}. Check desktop evidence.")
        print(f"Windows desktop tests passed on {sha}.")
        break
    jobs = request(f"actions/runs/{run}/jobs")["jobs"]
    step = next((s["name"] for j in jobs for s in j["steps"] if s["status"] == "in_progress"), info["status"])
    if step != previous:
        print(step, flush=True)
        previous = step
    time.sleep(10)
else:
    sys.exit("Timed out waiting for Windows checks.")
