// Shrinks new demo recordings in place without visible loss, once after recording, run in the repository root.
// Usage: dotnet run scripts/shrink-demos.cs
// Needs ffmpeg and gifsicle. Running it again on shrunk files loses quality, so run it only on new recordings.
using System.Diagnostics;

var demos = Directory.GetDirectories("demos").Where(dir => File.Exists(Path.Combine(dir, "demo.mp4")) || File.Exists(Path.Combine(dir, "demo.gif"))).Order().ToList();
if (demos.Count == 0)
{
    Console.Error.WriteLine("There are no demo recordings in demos/.");
    return 1;
}

foreach (var dir in demos)
{
    var mp4 = Path.Combine(dir, "demo.mp4");
    if (File.Exists(mp4))
    {
        var frames = int.TryParse(Run("ffprobe", "-v", "error", "-count_frames", "-show_entries", "stream=nb_read_frames", "-of", "csv=p=0", mp4), out var count) ? count : 0;
        if (frames <= 0)
        {
            Console.Error.WriteLine($"Cannot count the frames in {mp4}.");
            return 1;
        }

        // Drop exact repeats of the previous frame, but keep the last frame so the video ends at the same time.
        var graph = $"[0:v]split[a][b];[a]mpdecimate=hi=64:lo=64:frac=0[d];[b]select='eq(n\\,{frames - 1})'[l];[d][l]interleave";
        var output = Path.Combine(dir, "demo.min.mp4");
        Shrink(mp4, output, () => Run("ffmpeg", "-loglevel", "error", "-y", "-i", mp4, "-filter_complex", graph, "-fps_mode", "vfr",
            "-c:v", "libx264", "-preset", "veryslow", "-tune", "animation", "-bf", "0", "-crf", "20",
            "-pix_fmt", "yuv420p", "-movflags", "+faststart", "-an", output));
    }

    var gif = Path.Combine(dir, "demo.gif");
    if (File.Exists(gif))
    {
        var output = Path.Combine(dir, "demo.min.gif");
        Shrink(gif, output, () => Run("gifsicle", "-O3", "--lossy=20", "-o", output, gif));
    }
}

return 0;

// Writes a smaller copy with the command, then replaces the file with it.
static void Shrink(string file, string output, Action command)
{
    var before = new FileInfo(file).Length;
    command();
    File.Move(output, file, overwrite: true);
    Console.WriteLine($"{file}: {before / 1024} KB to {new FileInfo(file).Length / 1024} KB.");
}

// Runs a command and returns its output, and stops when it fails.
static string Run(string command, params string[] arguments)
{
    var start = new ProcessStartInfo(command) { RedirectStandardOutput = true, RedirectStandardError = true };
    foreach (var argument in arguments)
    {
        start.ArgumentList.Add(argument);
    }

    using var process = Process.Start(start) ?? throw new InvalidOperationException($"Cannot start {command}.");
    var error = process.StandardError.ReadToEndAsync();
    var output = process.StandardOutput.ReadToEnd();
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"{command} failed with exit code {process.ExitCode}: {error.Result.Trim()}");
    }

    return output.Trim();
}
