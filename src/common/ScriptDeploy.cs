using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;

namespace HermesInstallCn
{
    /// <summary>
    /// 把内嵌安装脚本落到磁盘。
    /// 老写法的坑：写死 %TEMP%\hermes-install-cn.ps1 —— 上一次运行（管理员/杀软/清理工具）
    /// 留下的只读文件、组策略或杀软拦写、文件被占用，都会直接抛
    /// “对路径…的访问被拒绝”，整台机器连安装界面都进不去。
    /// 现在：多候选目录 + 清属性 + 重试 + 换目录，全部失败才报错，报错里带每个候选的真实原因。
    /// </summary>
    internal static class ScriptDeploy
    {
        public const string FileName = "hermes-install-cn.ps1";

        /// <summary>返回脚本落地路径；report 里是落地情况与被跳过的候选（可直接打印/写日志）。</summary>
        public static string Deploy(byte[] data, out string report)
        {
            StringBuilder log = new StringBuilder();
            List<string> failures = new List<string>();
            string[] dirs = CandidateDirs();
            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                string path = Path.Combine(dir, FileName);
                try
                {
                    WriteScript(dir, path, data);
                    log.AppendLine("脚本落地: " + path);
                    for (int k = 0; k < failures.Count; k++) log.AppendLine("[跳过] " + failures[k]);
                    report = log.ToString();
                    return path;
                }
                catch (Exception ex)
                {
                    failures.Add(dir + " -> " + ex.GetType().Name + ": " + ex.Message);
                }
            }
            report = log.ToString();
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("安装脚本写不出去（所有候选目录都被拒绝）：");
            for (int i = 0; i < failures.Count; i++) sb.AppendLine("  " + failures[i]);
            sb.AppendLine("对策：按上面的路径手动删掉旧脚本后重跑；或关掉杀软的“脚本/行为防护”；或把本程序换个目录运行。");
            throw new IOException(sb.ToString());
        }

        private static void WriteScript(string dir, string path, byte[] data)
        {
            Directory.CreateDirectory(dir);
            Exception last = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    ClearBlockers(path);
                    File.WriteAllBytes(path, data);
                    long size = new FileInfo(path).Length;
                    if (size != data.Length)
                        throw new IOException("写入后大小不符: " + size + " != " + data.Length);
                    return;
                }
                catch (Exception ex)
                {
                    last = ex;
                    Thread.Sleep(150);
                }
            }
            throw last;
        }

        /// <summary>旧文件可能是只读/隐藏，也可能正被杀软复查；能清属性就清，清不掉交给外层换候选。</summary>
        private static void ClearBlockers(string path)
        {
            if (!File.Exists(path)) return;
            try { File.SetAttributes(path, FileAttributes.Normal); } catch { }
            try { File.Delete(path); } catch { }
        }

        private static string[] CandidateDirs()
        {
            List<string> dirs = new List<string>();
            // 首选自有目录：不跟别的程序抢 %TEMP% 根目录，也不受临时目录清理工具影响
            Add(dirs, Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "hermes-install-cn");
            string temp = Path.GetTempPath();
            Add(dirs, temp, "hermes-install-cn");
            Add(dirs, temp, null);
            Add(dirs, AppDomain.CurrentDomain.BaseDirectory, null);
            return dirs.ToArray();
        }

        private static void Add(List<string> dirs, string root, string sub)
        {
            if (string.IsNullOrEmpty(root)) return;
            string dir;
            try { dir = string.IsNullOrEmpty(sub) ? root : Path.Combine(root, sub); }
            catch { return; }
            for (int i = 0; i < dirs.Count; i++)
                if (string.Equals(dirs[i], dir, StringComparison.OrdinalIgnoreCase)) return;
            dirs.Add(dir);
        }
    }
}
