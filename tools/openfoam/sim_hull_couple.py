"""What the sim's slender-body hull side force and couple (HullFaceForces, Side Lift) give for the Delft hull at a drift
angle, to set beside the CFD drift runs (tools/openfoam/run_delft_drift.sh). Blender's Python (numpy):
    python3.13 -B tools/openfoam/sim_hull_couple.py
Same marching as the sim: 24 strips bow to stern, added mass rho pi d^2 / 2 per length, force U d(m w). Pose of Froude 0.3."""
import os, sys, math, numpy as np
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..'))
import panel_wave as pw
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')
SC=6.25; RHO=1025.0
t=np.array([[(-p[2]*SC,p[0]*SC,p[1]*SC) for p in tri] for tri in pw.read_obj(os.path.join(ROOT, 'Assets/Graphics/Models/DSYHS/Sysser01.obj'))])
t=t[:,::-1,:]
xm=0.03664*SC
tp=pw.pose(t,xm,0.041032,math.radians(0.0315))
h=pw.Hull(tp,stations=48)
x=h.x; d=-h.grid[:,0,2]      # x aft positive; depth of keel line below waterline per station
# the sim: 24 strips from the wet length, d = max face depth in the strip, marching bow to stern
n=24; x0,x1=x.min(),x.max(); dx=(x1-x0)/n
U=0.3*math.sqrt(9.81*10.0)
com=0.229   # aft of mid length (x positive aft)
for beta in (4,8,12):
    w=U*math.sin(math.radians(beta))
    # strip depths
    dk=[]
    for k in range(n):
        a=x0+k*dx; b=a+dx
        m=(x>=a-1e-9)&(x<=b+1e-9)
        dk.append(d[m].max() if m.any() else 0.0)
    qprev=0.0; F=0.0; M=0.0
    order=range(n)                    # bow is the low x: upstream first
    for k in order:
        if dk[k]<=0: continue
        q=RHO*math.pi*dk[k]**2/2*w
        f=U*(qprev-q); qprev=q
        xc=x0+(k+0.5)*dx
        F+=f; M+=f*(xc-com)
    # analytic Munk moment for the continuous body: M = rho*pi/2 * U*w * Int d^2 dx
    Mana=RHO*math.pi/2*U*w*np.trapezoid(d**2,x)
    print(f'beta {beta:2}: sim-style strips: side force {F:8.0f} N, moment about the centre of mass {M:8.0f} N m;  analytic Munk {Mana:8.0f} N m')
print('draft at stations (m):', np.round(d[::6],2))
