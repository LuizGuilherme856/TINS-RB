#if UNITY_EDITOR || DEVELOPMENT_BUILD || TINS_AUTOPLAY
using System;
using System.IO;
#if UNITY_STANDALONE_WIN && ENABLE_IL2CPP && !UNITY_EDITOR
using System.Runtime.InteropServices;
using System.Text;
#endif
using UnityEngine;
using Process=System.Diagnostics.Process;
using ProcessStartInfo=System.Diagnostics.ProcessStartInfo;

namespace TINS.Campaign
{
    internal sealed partial class SimulationManager
    {
        private double survival;
        private int legitimate,timeouts;
        private void TrackSummary(TrialResult trial)
        {
            if(!trial.Valid)return;
            survival+=trial.seconds;
            legitimate++;
            if(trial.outcome=="Timeout")timeouts++;
        }

#if UNITY_STANDALONE_WIN && ENABLE_IL2CPP && !UNITY_EDITOR
        // Process.Start is unavailable in the Windows IL2CPP player. Pass the executable
        // separately and never pass any result data through a shell.
        [StructLayout(LayoutKind.Sequential)]
        private struct Startup
        {
            public int size;
            public IntPtr reserved,desktop,title;
            public int x,y,width,height,columns,rows,fill,flags;
            public short show,reservedSize;
            public IntPtr reserved2,input,output,error;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct Child
        {
            public IntPtr process,thread;
            public int pid,tid;
        }
        [DllImport("kernel32.dll",EntryPoint="CreateProcessW",ExactSpelling=true,CharSet=CharSet.Unicode,SetLastError=true)]
        private static extern bool CreateProcess(string executable,StringBuilder command,IntPtr security,
            IntPtr threadSecurity,bool inherit,uint flags,IntPtr environment,string working,ref Startup startup,out Child child);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle,uint ms);
        [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr handle,out uint code);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        private static bool StartAnalyzer(ProcessStartInfo cmd)
        {
            foreach(string entry in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator))
            {
                var folder=entry.Trim().Trim('"');
                if(!Path.IsPathRooted(folder))continue;
                var exe=Path.Combine(folder,cmd.FileName);
                if(!File.Exists(exe))continue;
                var info=new Startup { size=Marshal.SizeOf<Startup>() };
                var args=new StringBuilder("\""+exe+"\" "+cmd.Arguments);
                if(!CreateProcess(exe,args,IntPtr.Zero,IntPtr.Zero,false,0x08000000,IntPtr.Zero,
                    cmd.WorkingDirectory,ref info,out Child child))continue;
                try
                {
                    return !PlaytestSession.CommandLine || (WaitForSingleObject(child.process,120000)==0 &&
                        GetExitCodeProcess(child.process,out uint code) && code==0);
                }
                finally { CloseHandle(child.thread);CloseHandle(child.process); }
            }
            throw new FileNotFoundException("python.exe fora do PATH");
        }
#endif
        partial void CompleteStudy()
        {
            string basic=$"# Auto Playtest • {config.version}\n\n{config.mission} · {config.difficulty} · {config.skill} · {config.strategy}\n\n"+
                $"{number} tentativas · {wins} vitórias · {timeouts} limites · {faults} falhas técnicas\n\n"+
                $"Tempo médio {survival/Math.Max(1,legitimate):F2} s · vitória {(double)wins/Math.Max(1,legitimate):P1}\n";
            if(legitimate<settings.limits.minSample)basic+="\nAmostra insuficiente para concluir sobre balanceamento.\n";
            LabProtocol.Save(Path.Combine(directory,"summary.md"),basic);
            if(number==0)return;
#if UNITY_EDITOR || UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX
            var root=Path.GetFullPath(Path.Combine(Application.dataPath,"..","Tools","AutoPlaytest"));
            string tool=Path.Combine(root,"balance.py");
            if(!File.Exists(tool))
            {
                Debug.LogWarning("[AutoPlaytest] Copie Tools/AutoPlaytest para junto do executável para obter o painel.");
                return;
            }
            // Only our packaged analyzer can run. Results, presets and labels never select executable code.
            try
            {
                var cmd=new ProcessStartInfo
                {
                    FileName=Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer?"python.exe":"python3",
                    Arguments="-I -B \""+tool+"\" \""+directory.TrimEnd(Path.DirectorySeparatorChar)+"\"",
                    WorkingDirectory=root,UseShellExecute=false,CreateNoWindow=true
                };
#if UNITY_STANDALONE_WIN && ENABLE_IL2CPP && !UNITY_EDITOR
                bool failed=!StartAnalyzer(cmd);
#else
                using var p=Process.Start(cmd);
                bool failed=PlaytestSession.CommandLine && (!p.WaitForExit(120000) || p.ExitCode!=0);
#endif
                if(failed)
                    Debug.LogWarning("[AutoPlaytest] O relatório avançado falhou. Veja summary.md e os dados brutos.");
            }
            catch(Exception ex){Debug.LogWarning("[AutoPlaytest] Python 3.10+ necessário para o painel. "+ex.Message);}
#endif
        }
    }
}
#endif
