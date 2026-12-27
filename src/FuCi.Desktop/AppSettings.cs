using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace FuCi.Desktop
{
    /// <summary>本机偏好。只保存输出文件夹等少量设置，不保存诗稿、原文或任何账号信息。</summary>
    internal sealed class AppSettings
    {
        public string OutputDirectory { get; set; }

        public AppSettings()
        {
            OutputDirectory = string.Empty;
        }

        public static AppSettings Load(string path)
        {
            AppSettings settings = new AppSettings();
            try
            {
                if (!File.Exists(path)) return settings;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                    int equals = line.IndexOf('=');
                    if (equals <= 0) continue;
                    string key = line.Substring(0, equals).Trim();
                    string value = line.Substring(equals + 1).Trim();
                    if (key == "output_directory") settings.OutputDirectory = value;
                }
            }
            catch
            {
                // 设置文件损坏或不可读时回退到默认值，不能阻止程序启动。
            }

            return settings;
        }

        public void Save(string path)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            string temp = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                string value = (OutputDirectory ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
                File.WriteAllText(temp, "# 浮辞设置 v1\r\noutput_directory=" + value + "\r\n", new UTF8Encoding(true));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally
            {
                if (File.Exists(temp))
                {
                    try { File.Delete(temp); }
                    catch { }
                }
            }
        }
    }

    /// <summary>
    /// 选择真正可写的输出位置。普通用户从资源管理器启动时优先用「文档\浮辞输出」；
    /// 若进程运行在低完整性沙箱里（或被安全策略限制），自动退到 LocalAppData、EXE 下的 FuCi-Data 或临时目录。
    /// </summary>
    internal static class ExportDirectoryService
    {
        public const string DefaultFolderName = "浮辞输出";

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr tokenHandle, int tokenInformationClass,
            IntPtr tokenInformation, int tokenInformationLength, out int returnLength);

        [DllImport("advapi32.dll")]
        private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint subAuthorityIndex);

        [DllImport("advapi32.dll")]
        private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        /// <summary>
        /// 读取进程令牌的 TokenIntegrityLevel。WindowsIdentity.Groups 不包含强制完整性标签，
        /// 不能拿它判断；这里直接读 TokenIntegrityLevel 的最后一个 RID（Low=0x1000，Medium=0x2000）。
        /// </summary>
        public static bool IsLowIntegrityProcess()
        {
            IntPtr token = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(GetCurrentProcess(), 0x0008, out token)) return false;
                int size = 0;
                GetTokenInformation(token, 25, IntPtr.Zero, 0, out size);
                if (size <= 0) return false;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    int returned;
                    if (!GetTokenInformation(token, 25, buffer, size, out returned)) return false;
                    IntPtr sid = Marshal.ReadIntPtr(buffer);
                    byte count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                    if (count == 0) return false;
                    int rid = Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(count - 1)));
                    return rid < 0x2000;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
            catch
            {
                // 无法读取令牌时按普通进程处理；真正写盘时仍会再次探测。
                return false;
            }
            finally
            {
                if (token != IntPtr.Zero) CloseHandle(token);
            }
        }

        public static bool IsWritableDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            try
            {
                if (File.Exists(path)) return false;
                Directory.CreateDirectory(path);
                string probe = Path.Combine(path, ".fuchi-write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (FileStream stream = new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 16, FileOptions.DeleteOnClose))
                {
                    stream.WriteByte(1);
                    stream.Flush();
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool TryPrepareDirectory(string input, out string normalized, out string error)
        {
            normalized = string.Empty;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(input))
            {
                error = "请输入或选择一个文件夹。";
                return false;
            }

            try
            {
                string expanded = Environment.ExpandEnvironmentVariables(input.Trim().Trim('"'));
                if (string.IsNullOrWhiteSpace(expanded))
                {
                    error = "请输入或选择一个文件夹。";
                    return false;
                }

                string full = Path.GetFullPath(expanded);
                if (File.Exists(full))
                {
                    error = "这个路径是一个文件，不是文件夹。";
                    return false;
                }

                Directory.CreateDirectory(full);
                if (!IsWritableDirectory(full))
                {
                    error = "当前用户没有在这个文件夹里写入的权限。";
                    return false;
                }

                normalized = full;
                return true;
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        public static string[] GetDefaultCandidates(string startupPath)
        {
            List<string> candidates = new List<string>();
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (!string.IsNullOrEmpty(documents)) candidates.Add(Path.Combine(documents, DefaultFolderName));
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(local)) candidates.Add(Path.Combine(local, "FuCi", "exports"));
            if (!string.IsNullOrEmpty(startupPath)) candidates.Add(Path.Combine(startupPath, "FuCi-Data", "exports"));
            try { candidates.Add(Path.Combine(Path.GetTempPath(), "FuCi", "exports")); }
            catch { }
            return candidates.ToArray();
        }

        public static string FindWritableDefault(string startupPath)
        {
            string[] candidates = GetDefaultCandidates(startupPath);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (IsWritableDirectory(candidates[i]))
                {
                    try { return Path.GetFullPath(candidates[i]); }
                    catch { return candidates[i]; }
                }
            }

            return string.Empty;
        }

        public static string ResolveStartupOutput(string saved, string startupPath, out bool usedFallback, out bool lowIntegrity)
        {
            lowIntegrity = IsLowIntegrityProcess();
            usedFallback = false;
            if (!string.IsNullOrWhiteSpace(saved))
            {
                string normalized;
                string error;
                if (TryPrepareDirectory(saved, out normalized, out error)) return normalized;
                usedFallback = true;
            }

            string discovered = FindWritableDefault(startupPath);
            if (discovered.Length > 0) return discovered;
            return string.Empty;
        }
    }
}
