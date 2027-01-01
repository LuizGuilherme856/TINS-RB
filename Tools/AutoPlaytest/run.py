"""Bounded, local headless worker pool. Each process owns an experiment and a log."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import ctypes
import json
import os
from pathlib import Path
import subprocess
import sys
import time
from balance import run

def free_mb():
    if os.name=='nt':
        class Info(ctypes.Structure):
            _fields_=[('length',ctypes.c_ulong),('load',ctypes.c_ulong),('total',ctypes.c_ulonglong),
                      ('avail',ctypes.c_ulonglong),('other',ctypes.c_ulonglong*5)]
        m=Info();m.length=ctypes.sizeof(m)
        if ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(m)):return m.avail//1048576
    elif hasattr(os,'sysconf'):
        return os.sysconf('SC_AVPHYS_PAGES')*os.sysconf('SC_PAGE_SIZE')//1048576
    return 0

def main():
    p=argparse.ArgumentParser()
    p.add_argument('exe',type=Path)
    p.add_argument('presets',nargs='+',type=Path)
    p.add_argument('--out',type=Path,required=True)
    p.add_argument('--workers',type=int,default=1)
    p.add_argument('--worker-mb',type=int,default=3200)
    p.add_argument('--timeout',type=int,default=300,help='Seconds without a completed run')
    args=p.parse_args()
    exe=args.exe.resolve(strict=True)
    cpu=max(1,((os.cpu_count() or 2)-1)//3)
    ram=free_mb()
    fit=max(1,(ram-2048)//max(512,args.worker_mb))
    workers=max(1,min(args.workers,len(args.presets),cpu,fit))
    home=args.out.resolve()/time.strftime('%Y%m%d-%H%M%S')
    home.mkdir(parents=True,exist_ok=False)
    print(f'{workers} worker(s), {ram} MB disponíveis. Resultados em {home}',flush=True)
    def simulate(job):
        i,preset=job
        root=home/str(i)
        root.mkdir()
        cmd=[str(exe),'-batchmode','-nographics','-job-worker-count','2','-logFile',str(root/'player.log'),
             '-autoPlaytest','-preset',str(preset.resolve(strict=True)),'-output',str(root)]
        with subprocess.Popen(cmd,cwd=exe.parent,creationflags=getattr(subprocess,'CREATE_NO_WINDOW',0)) as job:
            changed=time.monotonic();size=0
            while job.poll() is None:
                time.sleep(1)
                current=sum(f.stat().st_size for f in root.glob('*/runs.jsonl'))
                if current!=size:size=current;changed=time.monotonic()
                if time.monotonic()-changed>args.timeout:
                    job.kill()
                    (root/'technical.json').write_text(json.dumps(dict(outcome='Technical',reason='watchdog',preset=str(preset))))
                    return None
            if job.returncode:
                (root/'technical.json').write_text(json.dumps(dict(outcome='Technical',exitCode=job.returncode,preset=str(preset))))
            return job.returncode
    with ThreadPoolExecutor(max_workers=workers) as pool:
        codes=list(pool.map(simulate,enumerate(args.presets)))
    paths=[f.parent for f in sorted(home.glob('*/*/runs.jsonl')) if f.stat().st_size]
    if paths:run(paths,home)
    return int(any(code!=0 for code in codes) or len(paths)!=len(args.presets))

if __name__=='__main__':sys.exit(main())
