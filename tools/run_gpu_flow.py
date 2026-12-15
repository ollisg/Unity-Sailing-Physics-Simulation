"""Runs GPU water flow cases in the open Unity Editor and prints each report (docs/gpu-flow.md).

    python3 tools/run_gpu_flow.py refresh "name=try stl=Assets/Experiments/GpuFlow/Hulls/ilca_6kn_pose.stl kn=6"

"refresh" makes Unity import changed files; every other argument is one case, run in turn. Outside Play only."""
import os, sys, time

root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
folder = os.path.join(root, 'TestResults', 'gpu_flow')
status, flag = os.path.join(folder, 'status.txt'), os.path.join(folder, 'run.flag')


def text(path):
    return open(path).read() if os.path.exists(path) else ''


os.makedirs(folder, exist_ok=True)
for case in sys.argv[1:]:
    if os.path.exists(status):
        os.remove(status)
    with open(flag, 'w') as f:
        f.write(os.path.expanduser(case) + '\n')
    for _ in range(30):                             # the Editor takes the flag within a second or two
        time.sleep(2)
        if not os.path.exists(flag):
            break
    else:
        sys.exit('The Editor did not take ' + flag + ': is Unity open, outside Play, with no compile errors?')
    if case == 'refresh':
        time.sleep(15)                              # compiling
        continue
    waited, resent = 0, False
    while not text(status).startswith(('done', 'error', 'blew', 'stopped')):
        time.sleep(2)
        waited += 2
        # the Editor once took a flag and never started the case (2026-12-15, cause not found): hand it the case again
        if waited > 180 and not os.path.exists(status) and not os.path.exists(flag) and not resent:
            print('The Editor took the case but did not start it in 3 minutes: sending it again', file=sys.stderr, flush=True)
            with open(flag, 'w') as f:
                f.write(os.path.expanduser(case) + '\n')
            resent = True
    print(text(status), flush=True)
