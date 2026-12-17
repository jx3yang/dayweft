param([Parameter(Mandatory)][string] $Repo)

$ErrorActionPreference = 'Stop'
$stage = Join-Path ([IO.Path]::GetTempPath()) ("dayweft-build-" + [Guid]::NewGuid().ToString('N'))
New-Item -Path $stage -ItemType Directory | Out-Null
try {
    # Build from Windows storage. Do not copy the repo, caches, logs or user data.
    foreach ($relative in 'Windows/Dayweft', 'Windows/Dayweft/tessdata', 'Windows/DesktopTests', 'Evals/Fixtures', 'Prompts') {
        $target = Join-Path $stage $relative
        New-Item -Path $target -ItemType Directory -Force | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $Repo $relative) -File | Where-Object {
            if ($relative -eq 'Evals/Fixtures') { $_.Name -in 'resume.json', 'switching.json' }
            elseif ($relative -eq 'Prompts') { $_.Name -eq 'vision-v1.txt' }
            elseif ($relative -eq 'Windows/Dayweft/tessdata') { $_.Name -in 'eng.traineddata', 'LICENSE', 'NOTICE.md' }
            else { $_.Extension -in '.cs', '.xaml', '.csproj', '.manifest' }
        } | ForEach-Object {
            if ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unexpected linked source file' }
            Copy-Item -LiteralPath $_.FullName -Destination $target
        }
    }

    Push-Location -LiteralPath $stage
    try {
        dotnet.exe publish Windows/Dayweft -r win-x64 --self-contained true -c Release -o app
        if ($LASTEXITCODE -ne 0) { throw 'Dayweft publish failed' }
        $env:DAYWEFT_PROOF_DIR = Join-Path $stage 'desktop-proof'
        dotnet.exe run --project Windows/DesktopTests -c Release -- (Join-Path $stage 'app/Dayweft.exe')
        if ($LASTEXITCODE -ne 0) { throw 'Dayweft desktop tests failed' }
    } finally {
        Pop-Location
    }
} finally {
    try {
        $evidence = Join-Path $stage 'desktop-proof'
        if (Test-Path -LiteralPath $evidence) {
            $output = Join-Path $Repo ('.build/desktop-proof/' + (Split-Path $stage -Leaf))
            New-Item -Path $output -ItemType Directory -Force | Out-Null
            Get-ChildItem -LiteralPath $evidence -Filter '*.png' -File | ForEach-Object {
                Copy-Item -LiteralPath $_.FullName -Destination $output
            }
            Write-Host "Desktop evidence saved to $output"
        }
    } finally {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
