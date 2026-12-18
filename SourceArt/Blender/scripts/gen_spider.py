"""Write spec_SpiderBot.json: 8 legs (4 + mirror) placed by hip angle with mathutils.
Usage: blender -b --factory-startup -P gen_spider.py"""
import json, math, os
from mathutils import Vector, Matrix

H = 0.85                 # thorax centre height
HIP_R, HIP_DZ = 0.40, -0.12
L1, ELEV = 0.75, 40      # upper leg length, rise angle
REACH = 0.35             # foot lands this far outside the knee
ANG = [52, 18, -18, -52] # deg from -X toward the front (-Y)
P = "BST_RB_SpiderBot_"

def frame(x, up=Vector((0, 0, 1))):
    x = x.normalized(); y = up.cross(x).normalized(); z = x.cross(y)
    return Matrix((x, y, z)).transposed()

def euler(m):
    return [round(math.degrees(a), 2) for a in m.to_euler('XYZ')]

parts = [
    {"file": P+"02_Thorax.glb", "name": "Thorax", "scale": 0.9, "rot": [0,0,0], "loc": [0,0,H], "group": "Body"},
    {"file": P+"01_Head.glb", "name": "Head", "scale": [0.95,0.42,0.95], "rot": [0,0,0], "loc": [0,-0.6,H+0.02], "group": "Body"},
    {"file": P+"03_Abdomen.glb", "name": "Abdomen", "scale": 0.8, "rot": [-10,0,0], "loc": [0,0.78,H+0.06], "group": "Body"},
]
for i, a in enumerate(ANG):
    r = math.radians(a); d = Vector((-math.cos(r), -math.sin(r), 0))
    hip = Vector((0, 0, H + HIP_DZ)) + d * HIP_R
    du = (d * math.cos(math.radians(ELEV)) + Vector((0, 0, math.sin(math.radians(ELEV))))).normalized()
    knee = hip + du * L1
    foot = Vector((knee.x, knee.y, 0)) + d * REACH
    s1 = L1 / 1.047
    parts.append({"file": P+"04_LegUpper.glb", "name": f"LegUpper{i+1}", "scale": [s1, s1*0.22, s1],
                  "rot": euler(frame(du)), "loc": [round(c, 3) for c in (hip + knee) / 2], "mirror": True, "group": "Legs"})
    up = (knee - foot); L2 = up.length
    m = frame(up, d)                       # local X along the leg, then swap so local +Z runs foot -> knee
    m = Matrix((m.col[1], m.col[2], m.col[0])).transposed()
    parts.append({"file": P+"05_LegLower.glb", "name": f"LegLower{i+1}", "scale": round(L2 / 0.999, 3),
                  "rot": euler(m), "loc": [round(c, 3) for c in (knee + foot) / 2], "mirror": True, "group": "Legs"})
    ax = d.cross(Vector((0, 0, 1)))        # knee drum axis, across the leg plane
    mk = frame(d, ax)                       # local X along d, local Z = drum axis
    mk = Matrix((mk.col[0], mk.col[2], -mk.col[1])).transposed()  # local Y -> drum axis
    parts.append({"file": P+"06_Knee.glb", "name": f"Knee{i+1}", "scale": 0.17,
                  "rot": euler(mk), "loc": [round(c, 3) for c in knee], "mirror": True, "group": "Legs"})

out = os.path.join(os.path.dirname(os.path.abspath(__file__)), "spec_SpiderBot.json")
json.dump({"unit": "SpiderBot", "height": 1.4, "parts": parts}, open(out, "w"), indent=1)
print("WROTE", out, len(parts))
