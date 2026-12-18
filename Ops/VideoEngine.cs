using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace pxdCommander.Ops;

/// <summary>How hard to squeeze a video.</summary>
public enum VideoPreset
{
    /// <summary>H.265, looks the same as the original, usually about half the size.</summary>
    HighQuality,
    /// <summary>H.265, a little softer, usually a third of the size.</summary>
    Balanced,
    /// <summary>H.265 at 720p at most: much smaller, fine on a phone.</summary>
    Small,
    /// <summary>H.264 at 1080p at most: plays everywhere (older phones and TVs, chat apps, email).</summary>
    Share,
}

public static class VideoPresets
{
    public static string Label(VideoPreset p) => p switch
    {
        VideoPreset.HighQuality => "High quality (H.265)",
        VideoPreset.Balanced => "Balanced (H.265)",
        VideoPreset.Small => "Small, 720p (H.265)",
        _ => "For sharing, 1080p (H.264)",
    };

    public static string Hint(VideoPreset p) => p switch
    {
        VideoPreset.HighQuality => "Looks the same as the original; often about half the size",
        VideoPreset.Balanced => "A little softer; often a third of the size or less",
        VideoPreset.Small => "720p at most: much smaller, fine on a phone",
        _ => "1080p at most, in the format every phone, TV and chat app plays",
    };

    public static string Suffix(VideoPreset p) => p == VideoPreset.Share ? " (for sharing)" : " (compressed)";

    internal static (bool Hevc, int Quality, int MaxSide, int AudioKbps) Settings(VideoPreset p) => p switch
    {
        VideoPreset.HighQuality => (true, 23, 0, 160),
        VideoPreset.Balanced => (true, 27, 0, 128),
        VideoPreset.Small => (true, 29, 720, 96),
        _ => (false, 23, 1080, 128),
    };

    /// <summary>FFmpeg's video arguments for this preset with <paramref name="encoder"/>.</summary>
    internal static List<string> VideoArgs(VideoPreset preset, string encoder)
    {
        var (hevc, q, maxSide, _) = Settings(preset);
        var args = new List<string> { "-c:v", encoder };
        var qs = q.ToString(CultureInfo.InvariantCulture);
        if (encoder.EndsWith("_nvenc")) args.AddRange(["-preset", "p5", "-tune", "hq", "-rc", "vbr", "-cq", qs, "-b:v", "0"]);
        else if (encoder.EndsWith("_qsv")) args.AddRange(["-preset", "medium", "-global_quality", qs]);
        else if (encoder.EndsWith("_amf")) args.AddRange(["-quality", "balanced", "-rc", "cqp", "-qp_i", qs, "-qp_p", qs]);
        else args.AddRange(["-preset", "medium", "-crf", (hevc ? q - 1 : q).ToString(CultureInfo.InvariantCulture)]);
        if (hevc) args.AddRange(["-tag:v", "hvc1"]); // so Apple devices play it
        else args.AddRange(["-profile:v", "high"]);
        args.AddRange(["-pix_fmt", "yuv420p"]);
        if (maxSide > 0)
        {
            // The shorter side at most maxSide (portrait videos too), never enlarged, even sizes for the encoder.
            var m = maxSide.ToString(CultureInfo.InvariantCulture);
            args.AddRange(["-vf", $"scale=w='if(gte(iw,ih),-2,trunc(min({m},iw)/2)*2)':h='if(gte(iw,ih),trunc(min({m},ih)/2)*2,-2)'"]);
        }
        return args;
    }

    /// <summary>Hardware encoders first (fast, and they leave the processor free), then the software ones.</summary>
    internal static string[] EncoderChoices(VideoPreset p) => Settings(p).Hevc
        ? ["hevc_nvenc", "hevc_qsv", "hevc_amf", "libx265"]
        : ["h264_nvenc", "h264_qsv", "h264_amf", "libx264"];
}

/// <summary>
/// Compresses videos one after another with FFmpeg, each into "name (compressed).mp4" beside the original (which is
/// never changed). Progress follows FFmpeg's position in the video; cancel stops FFmpeg and removes the half-made file.
/// A result that isn't smaller than the original is thrown away and reported.
/// </summary>
internal sealed class TranscodeRunner(FileJob job, IJobUi ui, string ffmpeg, VideoPreset preset) : JobRunner(job, ui)
{
    private readonly List<(string Path, long Size)> _videos = [];
    private string? _encoder;
    private Process? _process;
    private string? _partial;

    protected override void Validate()
    {
        if (!File.Exists(ffmpeg)) Fail("FFmpeg isn't installed.");
        foreach (var s in Job.Sources) RequireFullPath(s);
    }

    protected override void Scan()
    {
        foreach (var s in Job.Sources)
        {
            try
            {
                var size = new FileInfo(s).Length;
                _videos.Add((s, size));
                Job.AddTotals(size, 1);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Job.AddProblem(s, ex.Message);
            }
        }
        Job.SetCurrent("Checking which video encoders this PC has…");
        _encoder = Core.Ffmpeg.PickEncoder(ffmpeg, VideoPresets.EncoderChoices(preset))
            ?? Fail<string>("This FFmpeg can't encode " + (VideoPresets.Settings(preset).Hevc ? "H.265" : "H.264") + ".");
    }

    private static T Fail<T>(string message) => throw new JobFailedException(message);

    protected override void Execute()
    {
        long before = 0;
        foreach (var (src, size) in _videos)
        {
            Job.Checkpoint();
            Job.SetCurrent(src);
            var folder = Path.GetDirectoryName(src)!;
            var output = Path.Combine(folder, Core.PathUtil.UniqueName(folder, Path.GetFileNameWithoutExtension(src) + VideoPresets.Suffix(preset), ".mp4"));
            var error = Encode(src, output, size, before, _encoder!);
            // Graphics-card encoders refuse some videos (very small or odd frame sizes): the processor's encoder takes those.
            if (error is not null && VideoPresets.EncoderChoices(preset)[^1] is var software && _encoder != software)
            {
                TryDelete(output);
                Job.SetDoneBytes(before);
                error = Encode(src, output, size, before, software);
            }
            if (error is not null)
            {
                TryDelete(output);
                Job.AddProblem(src, error);
            }
            else if (new FileInfo(output).Length >= size)
            {
                TryDelete(output);
                Job.AddProblem(src, "it's already about as small as it gets, so the original was kept as it is");
            }
            else Job.RecordCreated(output);
            before += size;
            Job.SetDoneBytes(before);
            Job.AddDone(0, 1);
        }
    }

    /// <summary>Runs FFmpeg on one video; null when it worked, else what went wrong.</summary>
    private string? Encode(string src, string output, long size, long before, string encoder)
    {
        var (_, _, _, audio) = VideoPresets.Settings(preset);
        var psi = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true,
        };
        foreach (var a in new[] { "-hide_banner", "-nostdin", "-y", "-i", src, "-map", "0:v:0", "-map", "0:a?", "-map_metadata", "0", "-sn", "-dn" })
            psi.ArgumentList.Add(a);
        foreach (var a in VideoPresets.VideoArgs(preset, encoder)) psi.ArgumentList.Add(a);
        foreach (var a in new[] { "-c:a", "aac", "-b:a", audio + "k", "-movflags", "+faststart", "-progress", "pipe:1", "-nostats", output })
            psi.ArgumentList.Add(a);

        _partial = output;
        using var p = Process.Start(psi) ?? throw new JobFailedException("FFmpeg didn't start.");
        _process = p;
        // Below normal: a game or anything else in front stays smooth while a long video runs.
        try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
        using var stop = Job.Token.Register(() => { try { p.Kill(true); } catch { } });

        double duration = 0;
        var tail = new Queue<string>();
        var errTask = Task.Run(() =>
        {
            while (p.StandardError.ReadLine() is { } line)
            {
                if (duration == 0 && DurationLine.Match(line) is { Success: true } m)
                    duration = TimeSpan.ParseExact(m.Groups[1].Value, @"hh\:mm\:ss\.ff", CultureInfo.InvariantCulture).TotalSeconds;
                lock (tail)
                {
                    tail.Enqueue(line.Trim());
                    if (tail.Count > 6) tail.Dequeue();
                }
            }
        });
        while (p.StandardOutput.ReadLine() is { } line)
        {
            if (!line.StartsWith("out_time_us=") || duration <= 0) continue;
            if (long.TryParse(line.AsSpan(12), out var us) && us > 0)
                Job.SetDoneBytes(before + (long)(size * Math.Clamp(us / 1e6 / duration, 0, 1)));
        }
        p.WaitForExit();
        errTask.Wait(2000);
        _process = null;
        Job.Checkpoint(); // cancelled: stop here (Cleanup removes the partial file)
        _partial = null;
        if (p.ExitCode == 0 && File.Exists(output)) return null;
        string[] last;
        lock (tail) last = tail.ToArray();
        // FFmpeg ends with "Conversion failed!"; the line that says why comes before it.
        var reason = last.LastOrDefault(l => l.Length > 0 && !l.StartsWith("[out#") && !l.StartsWith("Conversion failed") && !l.StartsWith("Error while")) ?? $"FFmpeg stopped with code {p.ExitCode}";
        return "FFmpeg couldn't compress it: " + reason;
    }

    private static readonly Regex DurationLine = new(@"Duration:\s*(\d\d:\d\d:\d\d\.\d\d)", RegexOptions.Compiled);

    protected override void Cleanup(bool succeeded)
    {
        try { _process?.Kill(true); } catch { }
        if (!succeeded && _partial is { } p)
        {
            try { _process?.WaitForExit(3000); } catch { }
            TryDelete(p);
        }
    }

    private static void TryDelete(string path)
    {
        for (var i = 0; i < 5; i++)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
                return;
            }
            catch (IOException) { Thread.Sleep(200); } // FFmpeg may still be letting go of it
            catch { return; }
        }
    }
}
