using System;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace Moniqi.Control.Transport
{
    public sealed class GameConnectionDiagnosis
    {
        public string Code, Title, Detail;
        public int ProcessId;
        public bool CanLoadFramework, CanElevate;
    }

    public static class GameConnectionDiagnostics
    {
        public static GameConnectionDiagnosis Evaluate(int gameCount, int processId, bool inspected, bool frameworkLoaded)
        {
            if (gameCount == 0) return new GameConnectionDiagnosis { Code = "game-missing", Title = "遊戲尚未啟動",
                Detail = "請先啟動 FF14；進入遊戲後再連線。控制台不能獨立執行副本。" };
            if (gameCount != 1) return new GameConnectionDiagnosis { Code = "multiple-games", Title = "檢測到多個遊戲客戶端",
                Detail = "請保留一個需要連線的 FF14 客戶端，再檢查連線，避免連線到其他客戶端。" };
            if (!inspected) return new GameConnectionDiagnosis { Code = "inspection-denied", Title = "無法讀取遊戲載入狀態",
                ProcessId = processId, CanElevate = true,
                Detail = "遊戲與控制台可能權限不同。可用管理員權限重新打開控制台再檢查；當前不能斷言衛月未載入。" };
            if (!frameworkLoaded) return new GameConnectionDiagnosis { Code = "framework-missing", Title = "遊戲已啟動，衛月尚未載入",
                ProcessId = processId, CanLoadFramework = true,
                Detail = "點選“載入衛月並連線”，使用專案現有載入器檢查版本並載入衛月與模擬器外掛。Windows 可能請求管理員授權。" };
            return new GameConnectionDiagnosis { Code = "bridge-unavailable", Title = "衛月已載入，模擬器尚未連線",
                ProcessId = processId,
                Detail = "請在衛月外掛管理器檢查「塔塔露幫手」是否啟用及有無載入錯誤，再點選“重新連線”。不會重複載入衛月。" };
        }

        public static GameConnectionDiagnosis Inspect()
        {
            try
            {
                var games = FindGames();
                if (games.Count != 1) return Evaluate(games.Count, 0, false, false);
                return InspectModules(games[0]);
            }
            catch (Exception e)
            {
                return new GameConnectionDiagnosis { Code = "inspection-error", Title = "連線檢查未完成", Detail = e.Message };
            }
        }

        static List<int> FindGames()
        {
            var snapshot = CreateToolhelp32Snapshot(2, 0);
            if (snapshot == new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
            try
            {
                var games = new List<int>();
                var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf(typeof(ProcessEntry)) };
                var found = Process32FirstW(snapshot, ref entry);
                while (found)
                {
                    if (string.Equals(entry.Exe, "ffxiv_dx11.exe", StringComparison.OrdinalIgnoreCase)) games.Add((int)entry.ProcessId);
                    found = Process32NextW(snapshot, ref entry);
                }
                if (Marshal.GetLastWin32Error() != 18) throw new Win32Exception(Marshal.GetLastWin32Error());
                return games;
            }
            finally { CloseHandle(snapshot); }
        }

        static GameConnectionDiagnosis InspectModules(int processId)
        {
            var snapshot = CreateToolhelp32Snapshot(0x18, (uint)processId);
            if (snapshot == new IntPtr(-1)) return Evaluate(1, processId, false, false);
            try
            {
                var entry = new ModuleEntry { Size = (uint)Marshal.SizeOf(typeof(ModuleEntry)) };
                var game = false; var kernel = false; var framework = false;
                var found = Module32FirstW(snapshot, ref entry);
                while (found)
                {
                    game |= string.Equals(entry.Name, "ffxiv_dx11.exe", StringComparison.OrdinalIgnoreCase);
                    kernel |= string.Equals(entry.Name, "kernel32.dll", StringComparison.OrdinalIgnoreCase);
                    framework |= string.Equals(entry.Name, "Dalamud.Boot.dll", StringComparison.OrdinalIgnoreCase);
                    found = Module32NextW(snapshot, ref entry);
                }
                return Evaluate(1, processId, game && kernel && Marshal.GetLastWin32Error() == 18, framework);
            }
            finally { CloseHandle(snapshot); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ProcessEntry
        {
            public uint Size, Usage, ProcessId;
            public UIntPtr Heap;
            public uint ModuleId, Threads, ParentId;
            public int Priority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct ModuleEntry
        {
            public uint Size, ModuleId, ProcessId, GlobalUsage, ProcessUsage;
            public IntPtr Base;
            public uint BaseSize;
            public IntPtr Module;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Path;
        }

        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Module32FirstW(IntPtr snapshot, ref ModuleEntry entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool Module32NextW(IntPtr snapshot, ref ModuleEntry entry);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

        public static string FindWorkspace(string consoleDirectory)
        {
            var directory = new DirectoryInfo(Path.GetFullPath(consoleDirectory));
            for (var i = 0; directory != null && i < 6; i++, directory = directory.Parent)
                if (File.Exists(Path.Combine(directory.FullName, "Native", "start-online-cn.ps1"))) return directory.FullName;
            throw new FileNotFoundException("找不到專案衛月載入器。請從專案內的“启动模拟器.cmd”啟動控制台。");
        }

        public static Process StartFrameworkLoader(string workspace, int processId)
        {
            var script = Path.Combine(workspace, "Native", "start-online-cn.ps1");
            if (!File.Exists(script) || processId <= 0) throw new InvalidOperationException("載入器或遊戲行程無效，請重新檢查連線。");
            return Process.Start(new ProcessStartInfo {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"),
                Arguments = "-NoProfile -ExecutionPolicy RemoteSigned -File \"" + script + "\" -GameProcessId " + processId + " -IncludePractice -Execute",
                WorkingDirectory = workspace, UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden
            });
        }
    }
}
