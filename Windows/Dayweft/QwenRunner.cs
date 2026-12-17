using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Dayweft;

// One local process per manual request. No paths, transcripts or images in arguments.
internal static class QwenRunner
{
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "qwen");
    private static readonly string Helper = Path.Combine(Folder, "dayweft-qwen.exe");
    internal static bool Available => File.Exists(Helper) && File.Exists(Path.Combine(Folder, "qwen.gguf"))
        && File.Exists(Path.Combine(Folder, "mmproj.gguf"));

    internal static async Task<string?> SummarizeAsync(byte[] png, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromMinutes(3));
        using var prompt = new StreamReader(typeof(QwenRunner).Assembly.GetManifestResourceStream("Vision.v1")!);
        var info = new ProcessStartInfo(Helper)
        {
            WorkingDirectory = Folder, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false, true)
        };
        var systemRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        info.Environment.Clear();
        info.Environment["SystemRoot"] = systemRoot;
        foreach (var arg in new[] { "--offline", "--no-warmup", "--log-disable", "-m", "qwen.gguf",
            "--mmproj", "mmproj.gguf", "--image", "-", "-c", "4096", "-n", "80", "--temp", "0",
            "-p", prompt.ReadToEnd().Trim() }) info.ArgumentList.Add(arg);

        token.ThrowIfCancellationRequested();
        using var child = Process.Start(info) ?? throw new InvalidOperationException();
        static void Stop(Process p)
        {
            try { if (!p.HasExited) p.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }
        using var cancel = deadline.Token.Register(() => Stop(child));
        try
        {
            var drain = child.StandardError.BaseStream.CopyToAsync(Stream.Null, deadline.Token);
            await child.StandardInput.BaseStream.WriteAsync(png, deadline.Token);
            child.StandardInput.Close();
            var buffer = new char[1024];
            int count = await child.StandardOutput.ReadBlockAsync(buffer.AsMemory(), deadline.Token);
            if (count == buffer.Length) return null;
            await child.WaitForExitAsync(deadline.Token);
            await drain;
            return child.ExitCode == 0 ? new string(buffer, 0, count).Trim() : null;
        }
        finally { Stop(child); }
    }
}
