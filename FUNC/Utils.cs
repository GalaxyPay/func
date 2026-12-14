using System.Diagnostics;
using System.Text.RegularExpressions;
using static System.Environment;
using static System.OperatingSystem;

namespace FUNC
{
    public partial class Utils
    {
        // FUNC_DATA_DIR relocates all of FUNC's state; the tests point it at a temp directory.
        public static readonly string appDataDir = GetEnvironmentVariable("FUNC_DATA_DIR") is { Length: > 0 } dir ? dir
            : IsMacOS() ? "/usr/local/share/func" : Path.Combine(GetFolderPath(SpecialFolder.CommonApplicationData), "func");

        public static string NodeDataParent(string name)
        {
            string nodeDataParent = appDataDir;
            string path = Path.Combine(appDataDir, $"{name}.data");
            try { nodeDataParent = File.ReadAllText(path); } catch { }
            return nodeDataParent.Trim();
        }

        // A caller-supplied node data parent directory. It ends up in process arguments,
        // a systemd unit and a launchd plist, so only accept an absolute, normalized path
        // made of ordinary path characters.
        [GeneratedRegex(@"^[\p{L}\p{N} _.:/\\-]+$")]
        private static partial Regex PathChars();

        public static string ValidateDataParent(string? path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new Exception("Path is required");
            path = path.Trim();
            if (!PathChars().IsMatch(path)) throw new Exception("Path contains unsupported characters");
            if (!Path.IsPathFullyQualified(path)) throw new Exception("Path must be absolute");
            string full = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (full != path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
                throw new Exception("Path must be normalized (no '..' or '.' segments)");
            if (full.Length == 0) throw new Exception("Path must not be the root directory");
            return full;
        }

        // A 25-word Algorand mnemonic. Whitespace is normalized to single spaces; anything
        // but lowercase words is rejected so the value can be written into a config file.
        public static string ValidateMnemonic(string? mnemonic)
        {
            if (string.IsNullOrWhiteSpace(mnemonic)) throw new Exception("Mnemonic is required");
            string[] words = mnemonic.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (words.Length != 25) throw new Exception("Mnemonic must be 25 words");
            foreach (string w in words)
            {
                if (w.Length > 16 || !w.All(c => c >= 'a' && c <= 'z'))
                    throw new Exception("Mnemonic must contain only lowercase words");
            }
            return string.Join(' ', words);
        }

        public static string Cap(string name)
        {
            return Thread.CurrentThread.CurrentCulture.TextInfo.ToTitleCase(name);
        }

        public record ProcResult(int ExitCode, string Stdout, string Stderr);

        // Run an executable directly (no shell), with optional environment variables and
        // working directory, capturing stdout, stderr and the exit code. Arguments are
        // passed as a list so no value is ever parsed by a shell.
        public static async Task<ProcResult> RunProcess(string fileName, IEnumerable<string> args, IDictionary<string, string>? env = null, string? workingDir = null)
        {
            Console.WriteLine($"{fileName} {string.Join(' ', args)}");
            Process p = new();
            p.StartInfo.FileName = fileName;
            foreach (string a in args) p.StartInfo.ArgumentList.Add(a);
            if (workingDir != null) p.StartInfo.WorkingDirectory = workingDir;
            if (env != null) foreach (var (k, v) in env) p.StartInfo.Environment[k] = v;
            p.StartInfo.UseShellExecute = false;
            p.StartInfo.RedirectStandardOutput = true;
            p.StartInfo.RedirectStandardError = true;
            p.Start();
            // Drain both pipes concurrently so a chatty stream cannot deadlock the process.
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            await Task.WhenAll(stdout, stderr);
            await p.WaitForExitAsync();
            return new ProcResult(p.ExitCode, stdout.Result, stderr.Result);
        }

        // Run an executable and return its stdout. A missing executable yields an empty
        // string rather than an exception, matching how a failed shell command behaved.
        public static async Task<string> Exec(string fileName, params string[] args)
        {
            try
            {
                return (await RunProcess(fileName, args)).Stdout;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"{fileName} failed: {ex.Message}");
                return string.Empty;
            }
        }

        public static Task<string> Sc(params string[] args) => Exec("sc.exe", args);
        public static Task<string> Systemctl(params string[] args) => Exec("systemctl", args);
        // Like Exec, but logs a failure: a bootstrap that loses a race with a bootout only
        // says so on stderr ("Bootstrap failed: 5: Input/output error").
        public static async Task<string> Launchctl(params string[] args)
        {
            try
            {
                var r = await RunProcess("launchctl", args);
                if (r.ExitCode != 0) Console.WriteLine($"launchctl {args.FirstOrDefault()} exited {r.ExitCode}: {r.Stderr.Trim()}");
                return r.Stdout;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"launchctl failed: {ex.Message}");
                return string.Empty;
            }
        }

        // Whether launchd still has the job loaded, running or not. A job being booted out
        // stays listed until its process has exited.
        public static async Task<bool> LaunchdLoaded(string label) =>
            (await Launchctl("list")).Split('\n').Any(l => l.Contains(label, StringComparison.OrdinalIgnoreCase));

        // Unloads a system launchd job and waits until it's gone. `launchctl bootout` can
        // return while launchd is still tearing the job down (algod takes seconds to exit),
        // and a bootstrap sent before then fails with "5: Input/output error", leaving the
        // job unloaded. Waits up to a minute; launchd SIGKILLs a job 20 s after SIGTERM.
        public static async Task LaunchdBootout(string label)
        {
            await Launchctl("bootout", $"system/{label}");
            for (int i = 0; i < 120; i++)
            {
                if (!await LaunchdLoaded(label)) return;
                await Task.Delay(500);
            }
            Console.WriteLine($"launchctl: {label} still loaded 60 s after bootout");
        }

        // Status of an OS service. `name` is the systemd unit / launchd label suffix
        // (e.g. "algorand", "reti"); `windowsName` is the Windows service name;
        // `macLabel` overrides the "func.<name>" launchd label.
        public static async Task<string> ServiceStatus(string name, string windowsName, string? macLabel = null)
        {
            if (IsWindows())
            {
                return ParseServiceStatus(await Sc("query", windowsName));
            }
            else if (IsLinux())
            {
                return ParseServiceStatus(await Systemctl("show", name, "--property=LoadState", "--property=ActiveState"));
            }
            else if (IsMacOS())
            {
                // `launchctl list` prints "PID Status Label" per loaded job; a PID of "-"
                // means loaded but not running. Not loaded but plist still on disk =
                // Stopped; no plist = Not Found.
                string label = macLabel ?? $"func.{name}";
                string list = await Launchctl("list");
                string? line = list.Split('\n').FirstOrDefault(l => l.Contains(label, StringComparison.OrdinalIgnoreCase));
                if (line != null) return line.TrimStart().StartsWith('-') ? "Stopped" : "Running";
                return File.Exists($"/Library/LaunchDaemons/{label}.plist") ? "Stopped" : "Not Found";
            }
            return "Unknown";
        }

        // Whether the OS starts the service when the computer boots, even after it was
        // stopped: null when that can't be told. Same names as ServiceStatus.
        public static async Task<bool?> StartsAtBoot(string name, string windowsName, string? macLabel = null)
        {
            if (IsWindows()) return ParseStartType(await Sc("qc", windowsName));
            if (IsLinux()) return ParseIsEnabled(await Systemctl("is-enabled", name));
            if (IsMacOS())
            {
                string label = macLabel ?? $"func.{name}";
                string plist = $"/Library/LaunchDaemons/{label}.plist";
                if (!File.Exists(plist)) return false;
                return LaunchdStartsAtBoot(File.ReadAllText(plist), await Launchctl("print-disabled", "system"), label);
            }
            return null;
        }

        // `sc qc`: START_TYPE 2 is AUTO_START (with or without DELAYED); 3 is DEMAND_START
        // and 4 DISABLED.
        internal static bool? ParseStartType(string qc)
        {
            Match m = Regex.Match(qc, @"START_TYPE\s*:\s*(\d+)");
            return m.Success ? m.Groups[1].Value == "2" : null;
        }

        // `systemctl is-enabled`: only "enabled" survives a reboot; "enabled-runtime"
        // lasts until one.
        internal static bool? ParseIsEnabled(string state) => state.Trim() switch
        {
            "enabled" => true,
            "disabled" or "masked" or "enabled-runtime" or "static" or "indirect" => false,
            _ => null,
        };

        // launchd loads every plist in /Library/LaunchDaemons at boot unless the job was
        // disabled, and starts it then if it asks to run at load or to be kept alive.
        internal static bool LaunchdStartsAtBoot(string plist, string printDisabled, string label)
        {
            bool disabled = Regex.IsMatch(printDisabled, $@"""{Regex.Escape(label)}""\s*=>\s*(disabled|true)");
            bool runs = Regex.IsMatch(plist, @"<key>(RunAtLoad|KeepAlive)</key>\s*(<true\s*/>|<dict>)");
            return runs && !disabled;
        }

        // Ensure a dedicated service account exists. On Linux it is created on demand;
        // on macOS the pkg postinstall creates it. Returns whether the account exists.
        public static async Task<bool> EnsureUnixUser(string user)
        {
            var id = await RunProcess("id", ["-u", user]);
            if (id.ExitCode == 0) return true;
            if (!IsLinux()) return false;
            var add = await RunProcess("useradd", ["--system", "--create-home", "--home-dir", $"/var/lib/{user}", "--shell", "/usr/sbin/nologin", user]);
            return add.ExitCode == 0;
        }

        public static async Task ChownRecursive(string owner, string path)
        {
            await Exec("chown", "-R", owner, path);
        }

        // Make a dir private to SYSTEM, Administrators and one service account, with
        // everything below it inheriting that. Well-known groups go by SID so this also
        // works on non-English Windows, where "Administrators" has another name.
        //
        // The two steps must stay separate: running the grants with /T would apply
        // /inheritance:r to every file too, and the (OI)(CI) grants don't take on files,
        // so each file would be left with an empty DACL that nobody can read.
        public static async Task RestrictWindowsDir(string dir, string account, string rights)
        {
            await Exec("icacls.exe", dir, "/inheritance:r",
                "/grant:r", "*S-1-5-18:(OI)(CI)F",
                "/grant:r", "*S-1-5-32-544:(OI)(CI)F",
                "/grant:r", $"{account}:(OI)(CI){rights}", "/Q");
            await Exec("icacls.exe", Path.Combine(dir, "*"), "/reset", "/T", "/Q");
        }

        public static async Task RestartWindowsService(string svc)
        {
            await StopWindowsService(svc);
            await Sc("start", svc);
        }

        // sc stop only asks the service to stop and returns while it's STOP_PENDING; wait
        // until it has actually stopped, so its binaries are released and a start succeeds.
        public static async Task StopWindowsService(string svc, int timeoutMs = 60000)
        {
            await Sc("stop", svc);
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (waited.ElapsedMilliseconds < timeoutMs)
            {
                string q = await Sc("query", svc);
                if (q.Contains("STOPPED") || q.Contains("1060")) return;
                await Task.Delay(500);
            }
            throw new Exception($"{svc} did not stop within {timeoutMs / 1000} s");
        }

        public static string ParseServiceStatus(string sc)
        {
            string status = "Unknown";
            if (IsWindows())
            {
                if (sc.Contains("1060")) { status = "Not Found"; }
                else if (sc.Contains("1  STOPPED")) { status = "Stopped"; }
                else if (sc.Contains("4  RUNNING")) { status = "Running"; }
            }
            else if (IsLinux())
            {
                if (sc.Contains("not-found")) { status = "Not Found"; }
                else if (sc.Contains("=inactive")) { status = "Stopped"; }
                else if (sc.Contains("=active")) { status = "Running"; }
            }
            return status;
        }
    }
}
