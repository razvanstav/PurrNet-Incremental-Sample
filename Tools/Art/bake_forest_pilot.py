"""Author the forest mechanic as a single faceted OBJ and a small shared color atlas."""
from pathlib import Path
import math
import numpy as np
from PIL import Image, ImageDraw


OUT = Path(__file__).resolve().parents[2] / "Assets/Art/ForestFloor/Resources"
PALETTE = [
    "#F0D8A5", "#FFF0CE", "#B59B76", "#EB962C", "#BD6425", "#794933",
    "#313C42", "#475058", "#222D34", "#122A34", "#265263", "#73E9EC",
    "#E49F3E", "#A9BBAB", "#647575", "#E1E9CD"
]
vertices = []
faces = []


def face(points, color):
    indices = list(range(len(vertices)+1, len(vertices)+1+len(points)))
    vertices.extend(points)
    faces.append((indices, color))


def profile(origin, rings, sides, colors, axis=(0,1,0), phase=0):
    # Each ring supplies axial height, X radius, local Z radius, and optional forward offset.
    direction = np.array(axis, dtype=float)
    direction /= np.linalg.norm(direction)
    side = np.array((1.,0.,0.)) if abs(direction[0]) < .9 else np.array((0.,0.,1.))
    side -= np.dot(side,direction)*direction
    side /= np.linalg.norm(side)
    front = np.cross(side, direction)
    rings3 = []
    for ring in rings:
        h, rx, rz = ring[:3]
        offset = ring[3] if len(ring) > 3 else 0
        rings3.append([origin + h*direction + math.sin(a)*rx*side + (math.cos(a)*rz+offset)*front
                       for a in ((i+phase)*2*math.pi/sides for i in range(sides))])
    for row in range(len(rings)-1):
        for i in range(sides):
            j = (i+1) % sides
            color = colors(row,i) if callable(colors) else colors[row]
            face((rings3[row][i], rings3[row][j], rings3[row+1][j], rings3[row+1][i]),color)
    face(rings3[0][::-1], colors(0,0) if callable(colors) else colors[0])
    face(rings3[-1], colors(len(rings)-2,0) if callable(colors) else colors[-1])


def tube(a, b, r1, r2, color, sides=8):
    delta = np.array(b)-np.array(a)
    profile(np.array(a), [(0,r1,r1),(np.linalg.norm(delta),r2,r2)], sides, [color],delta)


def collar(center, axis, radius, depth, color):
    vec = np.array(axis, dtype=float)
    tube(np.array(center)-vec*depth/2, np.array(center)+vec*depth/2, radius, radius, color, 12)


for s in (-1,1):
    x=s*.133
    profile(np.array((x,0,.027)), [(0,.119,.153),(.040,.133,.168),(.12,.13,.167),(.21,.105,.115)],8,[8,6,7],phase=.5)
    profile(np.array((x,.16,-.015)),[(0,.091,.092),(.12,.103,.105),(.22,.111,.108),(.36,.11,.105),
                                     (.46,.089,.092)],8,[8,7,6,4],phase=.5)
    profile(np.array((x,.28,.066)),[(0,.057,.044),(.044,.094,.069),(.115,.087,.06),(.141,.057,.04)],
            8,[5,12,4],phase=.5)

profile(np.array((0,.49,0)),[(0,.198,.155),(.11,.224,.17),(.17,.219,.156)],10,[6,8])
profile(np.array((0,.59,0)),[(0,.194,.154),(.10,.23,.175),(.32,.259,.175),(.425,.192,.144),(.45,.150,.121)],
        12,[4,3,3,12])
profile(np.array((0,.98,0)),[(0,.170,.129),(.10,.158,.135),(.15,.16,.13)],12,[6,8])
for s in (-1,1):
    shoulder = np.array((s*.219,.942,0))
    elbow = np.array((s*.304,.754,-.013))
    wrist = np.array((s*.302,.700,.115 if s == 1 else .043))
    tube(shoulder, elbow, .116, .082, 3)
    tube(elbow, wrist, .082, .074, 4)
    tube(wrist,wrist+np.array((0,-.076,.030)), .08,.068, 8)
    tube((s*.17,.986,.103),(s*.14,.762,.165), .035,.031, 6, 6)
    collar((s*.246,.925,0),(s,0,0),.089,.046,12)
profile(np.array((0,.649,.089)),[(0,.124,.084),(.049,.13,.098),(.081,.12,.08)],8,[8,7],phase=.5)

# Squared vacuum pack, twin clamps, vents and a coiled hose on the pilot's right.
profile(np.array((0,.59,-.163)),[(0,.167,.095),(.055,.218,.14),(.32,.218,.14),(.40,.18,.12)],
        8,[8,6,7],phase=.5)
for s in (-1,1):
    tube((s*.15,.68,-.286),(s*.15,.898,-.286), .028,.028, 8)
    tube((s*.073,.724,-.299),(s*.073,.864,-.299),.019,.019,11,6)
collar((0,.925,-.202),(0,1,0),.114,.064,12)
hose = [(.15,.691,-.252), (.228,.586,-.264), (.298,.528,-.196), (.34,.524,-.065),
        (.362,.551,.073), (.368,.615,.189), (.35,.685,.260)]
for a,b in zip(hose,hose[1:]):
    tube(a,b,.045,.045,7)
    for t in (.26,.62,.94):
        a0=np.array(a); vec=np.array(b)-a0
        collar(a0+t*vec,vec/np.linalg.norm(vec),.049,.016,8)
tube((.33,.704,.019),(.354,.700,.328),.067,.080,6)
tube((.354,.700,.328),(.354,.695,.446),.080,.115,12)
collar((.354,.694,.446),(0,0,1),.124,.045,8)
collar((.354,.694,.471),(0,0,1),.091,.008,9)
collar((.354,.694,.476),(0,0,1),.045,.007,10)

# Faceted sun helmet. The visor occupies the forward sector and climbs towards the crown.
def helmet_color(row,i):
    front_sector = i in (0,1,2,13,14,15)
    if row==0: return 8
    if row in (1,2) and front_sector:
        return (10 if i in (1,14) and row==2 else 9)
    if row==3 and i in (0,1,14,15): return 9
    if row==1 or (i in (3,12) and row>1): return 12
    if i in (6,9) and row>=3: return 2
    return 0 if row<4 or i%4!=0 else 1

profile(np.array((0,1.015,0)),[(0,.167,.150),(.077,.257,.230),(.195,.307,.280),
        (.37,.314,.298),(.490,.278,.258),(.57,.192,.187),(.608,.079,.084)],
        16,helmet_color)
visor_points = [(-.175,1.333,.244),(-.092,1.343,.286),(0,1.349,.301),(.092,1.343,.286),(.174,1.333,.245)]
for a,b in zip(visor_points,visor_points[1:]):
    tube(a,b,.014,.014,11,6)
for s in (-1,1):
    collar((s*.277,1.248,0),(s,0,0),.118,.085,6)
    collar((s*.321,1.248,0),(s,0,0),.095,.032,12)
    collar((s*.341,1.248,0),(s,0,0),.061,.014,11)

OUT.mkdir(parents=True,exist_ok=True)
# Keep the readable art source in metres. Unity's OBJ importer mirrors X for handedness.
with (OUT/"ForestMechanic.obj").open("w",encoding="ascii",newline="\n") as obj:
    obj.write("o ForestMechanic\ns off\n")
    for x,y,z in vertices:
        obj.write(f"v {x:.5f} {y:.5f} {z:.5f}\n")
    for i in range(len(PALETTE)):
        obj.write(f"vt {(i+.5)/len(PALETTE):.5f} 0.5\n")
    for indices,color in faces:
        obj.write("f "+" ".join(f"{i}/{color+1}" for i in indices)+"\n")
swatch=Image.new("RGB",(256,16))
for i,col in enumerate(PALETTE):
    ImageDraw.Draw(swatch).rectangle((16*i,0,16*i+15,15),fill=col)
swatch.save(OUT/"ForestMechanicPaint.png")
