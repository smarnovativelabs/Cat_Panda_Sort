"""Rebuild the loose toys on Floor 1 without changing rack data or toy identities.

From the Unity project root, run the following with Python 3 and NumPy 2.3.5:

    python Docs/RebakeFloorPiles.py
    python Docs/RebakeFloorPiles.py --floor Assets/CatPanda/Resources/CatPanda/Floor1.bytes --output Floor1-rebuilt.bytes

Use --mix-existing to mix the current baked spills in place and retain valid singles and pairs.
The first command reads the floor and prints its rebuilt checksum. Only --output
writes a file. NumPy is used for offline collision resolution during this bake.
Unity loads the baked Floor1.bytes directly.

"""
import argparse
from collections import defaultdict
from functools import partial
import hashlib
import math
from pathlib import Path
import random
import struct
import tempfile

try:
    import numpy as np
except ImportError:
    np = None

# Measured world-space footprints of fixtures, solid colliders and low wall trim.
# Fronts of doors and racks are available everywhere outside the physical geometry.
SOLIDS = [(-27.4609, 37.69032, 15.3809, 40.18968),
    (-27.06966, 23.12308, -24.57034, 24.49692),
    (-26.74207, 38.08744, 14.22747, 38.65256),
    (-13.39153, -1.13964, -11.94167, 1.18324),
    (13.81408, 7.14794, 13.99992, 7.74066),
    (-14.0364, -2.35968, 28.8054, 0.13968),
    (-13.47692, 36.60034, -12.10308, 39.09966),
    (-28.56968, 17.47895, -26.07032, 38.16725),
    (-26.77736, -0.70572, -14.19264, 19.03572),
    (13.98784, -0.61007, 16.48716, 37.48167),
    (-27.06966, 32.15998, -24.57034, 33.53382),
    (11.53507, -1.14144, 12.98493, 1.18144),
    (11.78308, 36.60034, 13.15692, 39.09966),
    (13.81408, 9.34264, 13.99992, 9.93536),
    (-28.29967, 24.32277, -25.80033, 32.58663),
    (-2.77072, 19.89696, -1.59152, 20.9256),
    (-2.77072, 8.25629, -1.59152, 9.28493),
    (-26.10813, 23.14439, -25.0795, 24.32359),
    (-26.10813, 32.19056, -25.0795, 33.36976),
    (4.93831, 27.87607, 6.11752, 28.9047)]
WALL_TRIM = [(-26.1156, 37.68709, 14.06091, 37.81319),
    (-6.94592, 0.0, 13.9611, 0.14442),
    (13.96109, 9.76602, 14.06091, 37.6871),
    (-14.29898, -0.0, -14.18801, 19.03856),
    (-26.1156, 18.90659, -14.29898, 19.03856),
    (-26.1156, 32.24018, -25.97523, 37.68709),
    (-26.1156, 19.03856, -25.97523, 24.2816),
    (13.9611, 0.0, 14.06091, 7.18587),
    (-14.18801, -0.0, -9.37985, 0.14442),
    (-26.23181, 26.33454, -26.04463, 28.41794),
    (-26.23181, 28.41794, -26.04463, 30.49222),
    (-26.1483, 26.34492, -26.06919, 30.48731),
    (-26.1483, 25.47268, -26.06919, 26.34492),
    (-26.1483, 24.60044, -26.06919, 25.38385),
    (-26.1483, 30.48731, -26.06919, 31.23076),
    (-26.14337, 31.93955, -25.99502, 32.32223),
    (-26.14337, 24.25242, -25.99502, 24.63509),
    (-26.1483, 31.30988, -26.06919, 31.9742),
    (-13.14583, 1.10381, -12.25602, 1.14431),
    (11.99018, 0.12473, 12.87999, 0.16523),
    (11.99018, 1.10381, 12.87999, 1.14431),
    (-13.14583, 36.80029, -12.25602, 36.84078),
    (11.99018, 36.80029, 12.87999, 36.84078),
    (-13.14583, 0.12473, -12.25602, 0.16522),
    (-13.14583, 37.77937, -12.25602, 37.81986),
    (11.99018, 37.77937, 12.87999, 37.81986),
    (-13.2852, 36.97021, -13.24363, 37.67167),
    (-12.15509, 36.97021, -12.11352, 37.67167),
    (11.85081, 36.97022, 11.89238, 37.67167),
    (-13.2852, 0.29466, -13.24363, 0.99611),
    (-12.15509, 0.29466, -12.11352, 0.99611),
    (11.85081, 0.29466, 11.89238, 0.99611),
    (12.98093, 36.97022, 13.02249, 37.67167),
    (12.98093, 0.29466, 13.02249, 0.99611),
    (-13.08081, 0.16522, -12.32082, 0.19449),
    (-13.08081, 36.84078, -12.32082, 36.87004),
    (-13.08081, 1.07455, -12.32082, 1.10381),
    (12.05521, 36.84078, 12.81519, 36.87004),
    (12.05521, 1.07455, 12.81519, 1.10381),
    (12.05521, 0.16523, 12.81519, 0.19449),
    (-13.24363, 37.03033, -13.21417, 37.60983),
    (-12.18455, 37.03033, -12.15509, 37.60983),
    (11.89238, 37.03033, 11.92184, 37.60983),
    (12.95147, 37.03033, 12.98093, 37.60983),
    (-13.24363, 0.35478, -13.21417, 0.93427),
    (-12.18455, 0.35478, -12.15509, 0.93427),
    (11.89238, 0.35478, 11.92184, 0.93427),
    (12.95147, 0.35478, 12.98093, 0.93427),
    (-12.15509, 0.12473, -12.11352, 0.32166),
    (-12.15509, 36.80029, -12.11352, 36.99721),
    (12.98093, 0.12473, 13.02249, 0.32166),
    (12.98093, 36.80029, 13.02249, 36.99721),
    (-13.2852, 0.96739, -13.24363, 1.14431),
    (11.85081, 0.96739, 11.89238, 1.14431),
    (-13.2852, 37.64294, -13.24363, 37.81986),
    (11.85081, 37.64295, 11.89238, 37.81986),
    (11.85081, 36.80029, 11.89238, 36.97022),
    (-13.2852, 0.12473, -13.24363, 0.29466),
    (11.85081, 0.12473, 11.89238, 0.29466),
    (-13.2852, 36.80029, -13.24363, 36.97021),
    (-12.28748, 1.10381, -12.11352, 1.14431),
    (12.84854, 1.10381, 13.02249, 1.14431),
    (-12.28748, 37.77937, -12.11352, 37.81986),
    (12.84854, 37.77937, 13.02249, 37.81986),
    (-26.1483, 25.38385, -26.06919, 25.47268),
    (11.85081, 0.12473, 12.02186, 0.16523),
    (11.85081, 36.80029, 12.02186, 36.84078),
    (-13.2852, 36.80029, -13.11415, 36.84078),
    (-13.2852, 0.12473, -13.11415, 0.16522),
    (-13.2852, 0.16522, -13.24363, 0.32166),
    (-13.2852, 36.84078, -13.24363, 36.99721),
    (11.85081, 36.84078, 11.89238, 36.99721),
    (11.85081, 0.16523, 11.89238, 0.32166),
    (-12.15509, 0.99611, -12.11352, 1.14431),
    (-12.15509, 37.67167, -12.11352, 37.81986),
    (12.98093, 0.99611, 13.02249, 1.14431),
    (12.98093, 37.67167, 13.02249, 37.81986),
    (12.87999, 0.12473, 13.02249, 0.16523),
    (-12.25602, 36.80029, -12.11352, 36.84078),
    (12.87999, 36.80029, 13.02249, 36.84078),
    (-12.25602, 0.12473, -12.11352, 0.16522),
    (-12.15509, 37.64294, -12.11352, 37.77937),
    (-12.15509, 0.96739, -12.11352, 1.10381),
    (12.98093, 37.64295, 13.02249, 37.77937),
    (12.98093, 0.96739, 13.02249, 1.10381),
    (11.85081, 1.10381, 11.99018, 1.14431),
    (-13.2852, 1.10381, -13.14583, 1.14431),
    (11.85081, 37.77937, 11.99018, 37.81986),
    (-13.2852, 37.77937, -13.14583, 37.81986),
    (12.84854, 0.12473, 12.98093, 0.16523),
    (-12.28748, 36.80029, -12.15509, 36.84078),
    (12.84854, 36.80029, 12.98093, 36.84078),
    (-12.28748, 0.12473, -12.15509, 0.16522),
    (11.89238, 1.10381, 12.02186, 1.14431),
    (-13.24363, 1.10381, -13.11415, 1.14431),
    (11.89238, 37.77937, 12.02186, 37.81986),
    (-13.24363, 37.77937, -13.11415, 37.81986),
    (-26.19534, 25.38385, -26.1483, 25.47268),
    (-26.06919, 25.38385, -26.02216, 25.47268),
    (-26.19534, 31.23076, -26.18156, 31.30988),
    (-26.03593, 31.23076, -26.02215, 31.30988),
    (11.69758, 37.81319, 14.06091, 37.8132),
    (14.0609, 35.44987, 14.06091, 37.8132),
    (6.97094, 37.81319, 9.33426, 37.8132),
    (9.33426, 37.81319, 11.69758, 37.8132),
    (-26.02216, 25.38385, -26.02215, 25.47268),
    (-26.19534, 31.23076, -26.1483, 31.23076),
    (-26.19534, 31.30988, -26.1483, 31.30988),
    (-26.18156, 31.23076, -26.06919, 31.23076),
    (-26.18156, 31.23076, -26.03593, 31.23076),
    (-26.18156, 31.30988, -26.03593, 31.30988),
    (-26.1156, 18.90659, -26.1156, 21.26991),
    (-26.1156, 23.57239, -26.1156, 25.99656),
    (-26.1156, 24.2816, -26.1156, 32.24018),
    (-26.1156, 30.72321, -26.1156, 33.08654),
    (-26.1156, 32.17129, -26.1156, 37.68709),
    (-26.1156, 35.44986, -26.1156, 37.81319),
    (-26.06919, 25.38385, -26.02215, 25.38385),
    (-26.06919, 25.47268, -26.02215, 25.47268),
    (-26.06919, 31.23076, -26.02215, 31.23076),
    (-26.06919, 31.30988, -26.02215, 31.30988),
    (-14.29898, -0.0, -11.93566, 0.0),
    (-10.09231, -0.06391, -10.09231, 0.13013),
    (-10.09231, -0.06391, -9.90437, -0.06391),
    (-9.90437, -0.06391, -9.90437, 0.13013),
    (-9.57233, 0.0, -7.20901, 0.0),
    (-9.49425, -0.00946, -9.49425, 0.18458),
    (-9.49425, -0.00946, -9.36587, -0.00946),
    (-9.49425, 0.18458, -9.36587, 0.18458),
    (-9.3675, 0.03433, -7.00812, 0.03433),
    (-9.36587, -0.00946, -9.36587, 0.18458),
    (-7.20901, 0.0, -4.84568, 0.0),
    (-7.00687, -0.00946, -7.00687, 0.18458),
    (-7.00687, -0.00946, -6.87849, -0.00946),
    (-7.00687, 0.18458, -6.87849, 0.18458),
    (-6.87849, -0.00946, -6.87849, 0.18458),
    (-6.36912, -0.06391, -6.36912, 0.13013),
    (-6.36912, -0.06391, -6.18118, -0.06391),
    (-6.18118, -0.06391, -6.18118, 0.13013),
    (11.69759, 0.0, 14.06091, 0.0),
    (13.88431, 7.19584, 13.88431, 7.32421),
    (13.88431, 7.19584, 14.07835, 7.19584),
    (13.88431, 7.32421, 14.07835, 7.32421),
    (13.88431, 9.68321, 13.88431, 9.81159),
    (13.88431, 9.68321, 14.07835, 9.68321),
    (13.88431, 9.81159, 14.07835, 9.81159),
    (13.97316, 6.47238, 14.1672, 6.47238),
    (13.97316, 6.66032, 14.1672, 6.66032),
    (13.97316, 10.19557, 14.1672, 10.19557),
    (13.97316, 10.38351, 14.1672, 10.38351),
    (14.03456, 7.29545, 14.03456, 9.68197),
    (14.06091, 7.08997, 14.06091, 9.4533),
    (14.06091, 7.18587, 14.06091, 9.76602),
    (14.06091, 9.4533, 14.06091, 11.81662),
    (14.07835, 7.19584, 14.07835, 7.32421),
    (14.07835, 9.68321, 14.07835, 9.81159),
    (14.1672, 6.47238, 14.1672, 6.66032),
    (14.1672, 10.19557, 14.1672, 10.38351)]
ROOM = (-26.07, .90, 13.85, 37.50)
WAVE_MARGIN = .055


def _index_obstacles(rack_bodies):
    bins = defaultdict(list)
    for bounds in rack_bodies + SOLIDS + WALL_TRIM:
        x0, z0, x1, z1 = bounds
        for iz in range(math.floor(z0 / 2), math.floor(z1 / 2) + 1):
            for ix in range(math.floor(x0 / 2), math.floor(x1 / 2) + 1):
                bins[ix, iz].append(bounds)
    return bins


def _available(obstacles, x0, z0, x1, z1):
    x0 -= WAVE_MARGIN
    z0 -= WAVE_MARGIN
    x1 += WAVE_MARGIN
    z1 += WAVE_MARGIN
    if x0 < ROOM[0] or z0 < ROOM[1] or x1 > ROOM[2] or z1 > ROOM[3]:
        return False
    if x0 < -14 and z0 < 19.28:
        return False
    for iz in range(math.floor(z0 / 2), math.floor(z1 / 2) + 1):
        for ix in range(math.floor(x0 / 2), math.floor(x1 / 2) + 1):
            for a, b, c, d in obstacles.get((ix, iz), ()):
                if x0 < c and a < x1 and z0 < d and b < z1:
                    return False
    return True


# Match PandaFloor.Spawn. Face the middle of the wall shelf along +Z.
SPAWN = (-7.84, 33.75)
STARTER = (SPAWN[0], SPAWN[1] + 2.71, 180.0)


def _clear_spawn(x, z, u, v, hx, hz):
    dx, dz = (SPAWN[0] - x, SPAWN[1] - z)
    if abs(dx) > 1.1 or abs(dz) > 1.1:
        return True
    # Reserve only the walker's physical capsule and the displacement wave. Toys can
    # occupy the floor immediately in front of the player and on either side.
    lx = max(0.0, abs(dx * u + dz * v) - hx)
    lz = max(0.0, abs(-dx * v + dz * u) - hz)
    return lx * lx + lz * lz >= 0.365 ** 2

def _ground_clear(available, toy_id, x, z, u, v, hx, hz, ex, ez):
    # The gap behind the last east shelf is hidden by the north corner trim.
    if x + ex > 13.15 and z + ez > 36.85:
        return False
    if not _clear_spawn(x, z, u, v, hx, hz):
        return False
    if not available(x - ex, z - ez, x + ex, z + ez):
        return False
    # Preserve the starter panda's direct pickup ray at its pin near the north wall.
    return not (toy_id and abs(x - STARTER[0]) < ex + .21
                and z + ez > STARTER[1] - .52 and z - ez < STARTER[1] + .18)


def overlaps(a, b):
    x, z, u, v, hx, hz, ex, ez = a
    bx, bz, bu, bv, bhx, bhz, bex, bez = b
    dx, dz = (bx - x, bz - z)
    if abs(dx) >= ex + bex or abs(dz) >= ez + bez:
        return False
    ca = abs(u * bu + v * bv)
    sa = abs(v * bu - u * bv)
    return (
        abs(dx * u + dz * v) < hx + bhx * ca + bhz * sa
        and abs(-dx * v + dz * u) < hz + bhx * sa + bhz * ca
        and abs(dx * bu + dz * bv) < bhx + hx * ca + hz * sa
        and abs(-dx * bv + dz * bu) < bhz + hx * sa + hz * ca
    )

def _footprint(x, z, yaw, hx, hz):
    angle = math.radians(yaw)
    u, v = math.cos(angle), -math.sin(angle)
    return x, z, u, v, hx, hz, abs(u)*hx + abs(v)*hz, abs(v)*hx + abs(u)*hz


def make_piles(dims, counts, order, rack_bodies=None):
    """Return (variant, support ID, x, z, yaw) for every toy in the supplied stock order.

    dims are the 25 model dimensions measured at rack scale 1. Each ground toy is
    rendered at scale 1.5. A separate support ID for each record puts every toy
    directly on the floor. Geometry and clearance distances use Unity world metres.
    """
    if rack_bodies is None:
        from RebakeRackLayout import fixtures, WIDTH, DEPTH
        rack_bodies = []
        for _, x, z, yaw in fixtures():
            width, depth = (DEPTH, WIDTH) if yaw % 180 else (WIDTH, DEPTH)
            rack_bodies.append((x-width/2, z-depth/2, x+width/2, z+depth/2))
    available = partial(_available, _index_obstacles(rack_bodies))
    # Leave some aisle space for correcting wedged toys late in a dense bake.
    reserve = [(-10, 6.1, -4, 7.0), (2, 14.5, 9, 15.4), (-22, 27.2, -15, 28.1),
               (-10, 10.4, -4, 11.3), (2, 18.7, 9, 19.6), (-21, 31.3, -15, 32.2)]

    def ground_clear(i, x, z, u, v, hx, hz, ex, ez):
        if any(x-ex < c and x+ex > a and z-ez < d and z+ez > b for a, b, c, d in reserve):
            return False
        return _ground_clear(available, i, x, z, u, v, hx, hz, ex, ez)
    if np is None:
        raise RuntimeError('The offline rebaker needs NumPy. Install it with: python -m pip install numpy==2.3.5')
    rng = random.Random(263171)
    if not 6600 <= len(order) <= 7000 or order[0] != 7 or [order.count(t) for t in range(len(counts))] != list(counts):
        raise ValueError('Incompatible toy identities')
    sizes = [(w * 0.75, h * 1.5, d * 0.75) for w, h, d in dims]
    poses = [None] * len(order)
    boxes = []
    toy_bins = defaultdict(list)
    edge_candidates = []
    # Each spill starts at a real rack mouth. Its dense offset landing patch opens
    # into a longer, narrower trail, with a few isolated rolls between patches.
    field_rng = random.Random(41725)
    plumes = []
    for x0, z0, x1, z1 in rack_bodies:
        cx, cz = (x0+x1)/2, (z0+z1)/2
        horizontal = x1-x0 > z1-z0
        if horizontal:
            directions = [(0,1)] if cz < 3 or (cx < -13 and cz < 21) else [(0,-1)] if cz > 35 else [(0,-1),(0,1)]
        else:
            directions = [(-1,0)] if cx > 12 else [(1,0)]
        for nx, nz in directions:
            tx, tz = -nz, nx
            drift = field_rng.uniform(-.66,.66)
            depth = field_rng.uniform(1.5,2.9)
            wide = field_rng.uniform(1.15,2.0)
            for reach, breadth, length, weight in ((1,wide,depth*.85,1),(2.2,wide*.62,depth*.96,.56)):
                d = depth*reach
                plumes.append((cx+nx*d+tx*drift*reach, cz+nz*d+tz*drift*reach,
                               tx,tz,nx,nz,breadth,length,weight))
    # Evaluate once on a shared 10 cm grid to keep the offline solve inexpensive.
    gx,gz=np.meshgrid(np.arange(-265,145)*.1,np.arange(4,381)*.1,indexing='ij')
    wx=gx+.38*np.sin(gz*1.21+gx*.32)+.19*np.sin(gx*1.93-gz*.34)
    wz=gz+.35*np.sin(gx*1.04-gz*.43)+.15*np.cos(gz*2.14+gx*.52)
    field=np.zeros_like(gx)
    for x,z,tx,tz,nx,nz,w,d,weight in plumes:
        dx,dz=wx-x,wz-z
        field=np.maximum(field,weight*np.exp(-.64*(((tx*dx+tz*dz)/w)**2+((nx*dx+nz*dz)/d)**2)))
    # Scalloped patches of exposed floor at the spawn and along the aisles let
    # distinct piles read even at eye height. Individual roll-outs can cross them.
    gaps=np.ones_like(field)
    clearings = [(-5.1,32.75,1.52,1.86),(-9.0,34.25,1.4,1.65),
                       (1.4,27.4,1.75,2.1),(-5.1,22.1,2.3,1.55),
                       (6.7,20.7,2.0,1.95),(-19.8,29.4,2.2,1.7),
                       (-7.5,7.0,1.8,2.15),(3.0,9.3,2.0,1.7)]
    for x,z,rx,rz in clearings:
        radius=((wx-x)/rx)**2+((wz-z)/rz)**2
        gaps=np.minimum(gaps,np.clip((radius-.55)/.63,.018,1))
    field *= gaps
    def density(x,z):
        return float(field[round(x*10)+265,round(z*10)-4])
    def in_drift(toy_id,x,z):
        if toy_id==0:
            return True
        ix,iz=round(x*10)+265,round(z*10)-4
        if not (0<=ix<field.shape[0] and 0<=iz<field.shape[1]):
            return False
        roll=((toy_id*2654435761)&0xffffffff)/4294967296
        return roll < min(1,.055+field[ix,iz]*6.8)*gaps[ix,iz]

    def box(t, x, z, angle):
        w, _, d = sizes[t]
        return _footprint(x, z, angle, w + .0035, d + .0035)

    def cells(b):
        x, z, _, _, _, _, ex, ez = b
        for j in range(math.floor((z - ez) * 1.75), math.floor((z + ez) * 1.75) + 1):
            for i in range(math.floor((x - ex) * 1.75), math.floor((x + ex) * 1.75) + 1):
                yield (i, j)

    def place(toy_id, x, z, yaw, force=False):
        t = order[toy_id]
        shape = box(t, x, z, yaw)
        if not in_drift(toy_id, x, z) or not ground_clear(toy_id, *shape):
            return False
        occupied = list(cells(shape))
        for k in occupied:
            if not force and any((overlaps(shape, boxes[j]) for j in toy_bins.get(k, ()))):
                return False
        index = len(boxes)
        boxes.append(shape)
        for k in occupied:
            toy_bins[k].append(index)
        for side in range(4):
            for _ in range(2):
                edge_candidates.append((index, side))
        poses[toy_id] = (t, toy_id, x, z, yaw % 360)
        return True
    if not place(0, *STARTER):
        raise ValueError('Starter clashes with store geometry')
    sites = []
    alpha, beta = (0.7548776662466927, 0.5698402909980532)
    for i in range(1, 66001):
        x = -26.07 + 39.92 * ((0.321 + i * alpha) % 1)
        z = 0.9 + 36.6 * ((0.119 + i * beta) % 1)
        if available(x, z, x, z):
            priority = rng.random() ** (1 / (0.018 + 2.6 * density(x, z) ** 2.2))
            sites.append((-priority, x, z))
    sites.sort()
    cursor = 0
    toy_ids = list(range(1, len(order)))
    # Place larger models early and interleave variants with seeded random priorities.
    toy_ids.sort(key=lambda toy_id: -(sizes[order[toy_id]][0] * sizes[order[toy_id]][2]) ** 0.82 * rng.uniform(0.7, 1.38))

    def drift_angle(x, z):
        return (
            62 * math.sin(x * 0.49 + z * 0.34)
            + 48 * math.cos(z * 0.57 - x * 0.13)
            + rng.uniform(-66, 66) + 180 * rng.randrange(2)
        )

    def random_site(toy_id, tries):
        nonlocal cursor
        for _ in range(tries):
            _, x, z = sites[cursor % len(sites)]
            cursor += 1
            yaw = drift_angle(x, z)
            if place(toy_id, x, z, yaw):
                return True
        return False

    def edge_site(toy_id, tries):
        t = order[toy_id]
        w, _, d = sizes[t]
        for _ in range(tries):
            if not edge_candidates:
                break
            k = rng.randrange(len(edge_candidates))
            index, side = edge_candidates[k]
            edge_candidates[k] = edge_candidates[-1]
            edge_candidates.pop()
            x, z, u, v, hx, hz, _, _ = boxes[index]
            if side < 2:
                nx, nz, ta, tb, normal, tangent = (u, v, -v, u, hx, hz)
            else:
                nx, nz, ta, tb, normal, tangent = (-v, u, u, v, hz, hx)
            if side % 2:
                nx, nz = (-nx, -nz)
            anchor = math.degrees(math.atan2(-v, u))
            delta = rng.uniform(-19.0, 19.0)
            yaw = anchor + 90 * rng.randrange(4) + delta
            cosine = math.cos(math.radians(yaw))
            cv = -math.sin(math.radians(yaw))
            wproj = abs(nx * cosine + nz * cv) * (w + 0.0035) + abs(-nx * cv + nz * cosine) * (d + 0.0035)
            tproj = abs(ta * cosine + tb * cv) * w + abs(-ta * cv + tb * cosine) * d
            away = normal + wproj + rng.uniform(0.002, 0.035)
            along = rng.uniform(-1, 1) * (tangent * 0.85 + tproj * 0.25)
            if place(toy_id, x + nx * away + ta * along, z + nz * away + tb * along, yaw):
                return True
        return False
    deferred = []
    for placement_index, toy_id in enumerate(toy_ids):
        if (
            random_site(toy_id, 4 if placement_index < 2700 else 6)
            or edge_site(toy_id, 8 if placement_index < 4100 else 27)
            or random_site(toy_id, 15)
        ):
            continue
        deferred.append(toy_id)
    if deferred:
        # Try newly exposed edge positions before inserting the remaining small toys.
        for i in range(len(boxes)):
            for side in range(4):
                edge_candidates.append((i, side))
        remaining = []
        for toy_id in deferred:
            if not (edge_site(toy_id, 50) or random_site(toy_id, 280)):
                remaining.append(toy_id)
        deferred = remaining
    for toy_id in deferred:
        # Minimize initial contact depth for the remaining small toys, then resolve all contacts.
        best = 1000000000.0
        candidate = None
        for _ in range(350):
            _, x, z = rng.choice(sites)
            yaw = drift_angle(x, z)
            a = box(order[toy_id], x, z, yaw)
            if not in_drift(toy_id, x, z) or not ground_clear(toy_id, *a):
                continue
            score = 0.0
            for j in {i for key in cells(a) for i in toy_bins.get(key, ())}:
                b = boxes[j]
                if not overlaps(a, b):
                    continue
                dx = b[0] - x
                dz = b[1] - z
                ca = abs(a[2] * b[2] + a[3] * b[3])
                sa = abs(a[3] * b[2] - a[2] * b[3])
                pen = min(
                    a[4] + b[4] * ca + b[5] * sa - abs(dx * a[2] + dz * a[3]),
                    a[5] + b[4] * sa + b[5] * ca - abs(-dx * a[3] + dz * a[2]),
                    b[4] + a[4] * ca + a[5] * sa - abs(dx * b[2] + dz * b[3]),
                    b[5] + a[4] * sa + a[5] * ca - abs(-dx * b[3] + dz * b[2]),
                )
                score += 0.00015 + pen * pen
                if score >= best:
                    break
            if score < best:
                best = score
                candidate = (x, z, yaw)
            if best == 0:
                break
        if candidate is None or not place(toy_id, *candidate, force=True):
            raise RuntimeError('Cannot seed the loose-toy floor.')
    if not _separate_ground(poses, sizes, ground_clear, reserve):
        _repair_spills(poses, sizes, box, cells, overlaps, ground_clear)
        return poses
    # A tipped box leaves singles and pairs beyond the main mass. Roll a few
    # neighbours into each exposed patch, keeping every original stock ID.
    settled = [box(t,x,z,yaw) for t,_,x,z,yaw in poses]
    lookup = defaultdict(set)
    for i,shape in enumerate(settled):
        for key in cells(shape):
            lookup[key].add(i)
    moved = set()
    for cx,cz,rx,rz in clearings:
        filled = 0
        for _ in range(220):
            if filled==5:
                break
            theta=rng.uniform(0,2*math.pi)
            radius=math.sqrt(rng.random())*.89
            x,z=cx+rx*radius*math.cos(theta),cz+rz*radius*math.sin(theta)
            choices=[i for i,(t,_,ox,oz,_) in enumerate(poses) if i and i not in moved
                     and .9**2 < (ox-x)**2+(oz-z)**2 < 3.2**2 and gaps[round(ox*10)+265,round(oz*10)-4]>.65]
            if not choices:
                continue
            i=rng.choice(choices);t,col,_,_,_=poses[i];yaw=rng.uniform(0,360)
            shape=box(t,x,z,yaw)
            if not ground_clear(i,*shape):
                continue
            # Keep a little breathing space around a rolled-away toy.
            padded=shape[:4]+(shape[4]+.15,shape[5]+.15,shape[6]+.22,shape[7]+.22)
            if any(j!=i and overlaps(padded,settled[j]) for key in cells(padded) for j in lookup[key]):
                continue
            for key in cells(settled[i]):
                lookup[key].discard(i)
            for key in cells(shape):
                lookup[key].add(i)
            poses[i]=(t,col,x,z,yaw);settled[i]=shape;moved.add(i);filled+=1
    if len(moved)<25:
        raise RuntimeError('Too few isolated roll-outs beyond the dense spills.')
    return poses


def _separate_ground(poses, sizes, ground_clear, reserve):
    """Project collisions apart along their shortest separating axes, keeping each toy on the floor."""
    count = len(poses)
    x = np.array([p[2] for p in poses])
    z = np.array([p[3] for p in poses])
    a = np.radians([p[4] for p in poses])
    u = np.cos(a)
    v = -np.sin(a)
    # These conservative solver extents leave physical separation at convergence.
    hx = np.array([sizes[p[0]][0] + 0.0045 for p in poses])
    hz = np.array([sizes[p[0]][2] + 0.0045 for p in poses])
    ex = np.abs(u) * hx + np.abs(v) * hz
    ez = np.abs(v) * hx + np.abs(u) * hz

    def legal(i, xx, zz):
        return ground_clear(i, xx, zz, u[i], v[i], hx[i], hz[i], ex[i], ez[i])
    # Bucket positions to find potential collisions efficiently.

    def neighbours():
        cells = defaultdict(list)
        left = []
        right = []
        for i, (xx, zz) in enumerate(zip(x, z)):
            ix, iz = (math.floor(xx), math.floor(zz))
            for jz in (iz - 1, iz, iz + 1):
                for jx in (ix - 1, ix, ix + 1):
                    for j in cells.get((jx, jz), ()):
                        if abs(xx - x[j]) < ex[i] + ex[j] + 0.15 and abs(zz - z[j]) < ez[i] + ez[j] + 0.15:
                            left.append(i)
                            right.append(j)
            cells[ix, iz].append(i)
        return (np.asarray(left), np.asarray(right))
    def reseat_wedged(pairs):
        # Order 10 cm floor samples by distance to the nearest toy. Check actual
        # oriented footprints before committing an individual move.
        xs = np.arange(ROOM[0], ROOM[2], .10)
        zs = np.arange(ROOM[1], ROOM[3], .10)
        clearance = np.full((len(zs), len(xs)), .8)
        for iz, zz in enumerate(zs):
            for ix, xx in enumerate(xs):
                if not ground_clear(1, xx, zz, 1, 0, 0, 0, 0, 0):
                    clearance[iz, ix] = 0

        def reserve_footprint(i):
            margin = max(ex[i], ez[i]) + .8
            ix = slice(*np.searchsorted(xs, [x[i]-margin, x[i]+margin]))
            iz = slice(*np.searchsorted(zs, [z[i]-margin, z[i]+margin]))
            dx, dz = xs[ix][None, :] - x[i], zs[iz][:, None] - z[i]
            across = np.maximum(0, abs(dx*u[i] + dz*v[i]) - hx[i])
            along = np.maximum(0, abs(-dx*v[i] + dz*u[i]) - hz[i])
            np.minimum(clearance[iz, ix], np.hypot(across, along), out=clearance[iz, ix])

        for i in range(count):
            reserve_footprint(i)
        moved = set()
        for left, right in pairs:
            if left in moved or right in moved:
                continue
            i = right if left == 0 or hx[right]*hz[right] < hx[left]*hz[left] else left
            possible = np.flatnonzero(clearance >= min(hx[i], hz[i]))
            for cell in possible[np.argsort(-clearance.flat[possible], kind='stable')]:
                iz, ix = divmod(int(cell), len(xs))
                xx, zz = xs[ix], zs[iz]
                if not legal(i, xx, zz):
                    continue
                dx, dz = x - xx, z - zz
                near = np.flatnonzero((abs(dx) < ex + ex[i]) & (abs(dz) < ez + ez[i]))
                c = abs(u[near]*u[i] + v[near]*v[i])
                s = abs(v[near]*u[i] - u[near]*v[i])
                dx, dz = dx[near], dz[near]
                if np.any((abs(dx*u[i] + dz*v[i]) < hx[i] + hx[near]*c + hz[near]*s) &
                          (abs(-dx*v[i] + dz*u[i]) < hz[i] + hx[near]*s + hz[near]*c) &
                          (abs(dx*u[near] + dz*v[near]) < hx[near] + hx[i]*c + hz[i]*s) &
                          (abs(-dx*v[near] + dz*u[near]) < hz[near] + hx[i]*s + hz[i]*c)):
                    continue
                x[i], z[i] = xx, zz
                reserve_footprint(i)
                moved.add(i)
                break

    reseated = False
    for step in range(2200):
        if step % 20 == 0 or reseated:
            reseated = False
            left_ids, right_ids = neighbours()
            cosine = np.abs(u[left_ids] * u[right_ids] + v[left_ids] * v[right_ids])
            sine = np.abs(v[left_ids] * u[right_ids] - u[left_ids] * v[right_ids])
            radii = np.stack((
                hx[left_ids] + hx[right_ids] * cosine + hz[right_ids] * sine,
                hz[left_ids] + hx[right_ids] * sine + hz[right_ids] * cosine,
                hx[right_ids] + hx[left_ids] * cosine + hz[left_ids] * sine,
                hz[right_ids] + hx[left_ids] * sine + hz[left_ids] * cosine,
            ))
            ax = np.stack((u[left_ids], -v[left_ids], u[right_ids], -v[right_ids]))
            az = np.stack((v[left_ids], u[left_ids], v[right_ids], u[right_ids]))
        delta = (x[right_ids] - x[left_ids]) * ax + (z[right_ids] - z[left_ids]) * az
        pen = radii - np.abs(delta)
        depth = np.min(pen, axis=0)
        worst = depth.max()
        if step in (400, 800, 1200, 1600, 2000):
            if step == 1200:
                reserve.clear()
            stuck = np.flatnonzero(depth >= .004)
            reseat_wedged(zip(left_ids[stuck], right_ids[stuck]))
            reseated = True
            continue
        if worst < 0.004:
            # Rebuild the complete set once at this pose before accepting convergence.
            if step % 20:
                continue
            for i, (t, c, _, _, yaw) in enumerate(poses):
                poses[i] = (t, c, float(x[i]), float(z[i]), yaw)
            return True
        hits = np.where(depth > 0.0008)[0]
        axis = np.argmin(pen[:, hits], axis=0)
        amount = (depth[hits] + 0.0006) * np.where(delta[axis, hits] < 0, -1.0, 1.0) * 0.63
        dx = amount * ax[axis, hits]
        dz = amount * az[axis, hits]
        # The starter stays under the crosshair. Its neighbour absorbs the full correction.
        right_share = np.where(left_ids[hits] == 0, 2.0, 1.0)
        left_share = np.where(right_ids[hits] == 0, 2.0, 1.0)
        sx = np.bincount(right_ids[hits], dx * right_share, count) - np.bincount(left_ids[hits], dx * left_share, count)
        sz = np.bincount(right_ids[hits], dz * right_share, count) - np.bincount(left_ids[hits], dz * left_share, count)
        degree = np.bincount(right_ids[hits], minlength=count) + np.bincount(left_ids[hits], minlength=count)
        divisor = np.maximum(1.0, degree * 0.49)
        sx /= divisor
        sz /= divisor
        for i in np.flatnonzero(degree):
            if i == 0:
                continue
            ox, oz = (x[i], z[i])
            nx, nz = (ox + sx[i], oz + sz[i])
            if legal(i, nx, nz):
                x[i] = nx
                z[i] = nz
            elif legal(i, nx, oz):
                x[i] = nx
            elif legal(i, ox, nz):
                z[i] = nz
    for i, (t, col, _, _, yaw) in enumerate(poses):
        poses[i] = (t, col, float(x[i]), float(z[i]), yaw)
    return False


PACKING_AISLES = [(-10.75, 5.28, 9.85, 7.92), (-10.75, 13.68, 9.85, 16.32),
              (-22.60, 26.28, -4.20, 28.90), (-10.75, 10.05, 9.85, 12.12),
              (-22.60, 30.48, -9.95, 33.12)]


def _repair_spills(poses, sizes, box, cells, overlaps, ground_clear):
    # Repack only the spills needed to clear residual contacts. These strips
    # lie in the open aisles between the back-to-back shelf banks.
    aisles = PACKING_AISLES
    shapes = []
    index = defaultdict(list)
    pending = set()
    for i, (variant, _, x, z, yaw) in enumerate(poses):
        # Narrow phase uses the actual toy size with 0.1 mm clearance. The
        # broader padded bounds keep neighbouring toys clear of a repacked aisle.
        x, z, u, v, _, _, ex, ez = box(variant, x, z, yaw)
        hx, _, hz = sizes[variant]
        shape = x, z, u, v, hx + .0001, hz + .0001, ex, ez
        shapes.append(shape)
        if any(overlaps(shape, shapes[j]) for key in cells(shape) for j in index[key]):
            pending.add(i)
        else:
            for key in cells(shape):
                index[key].append(i)
    if not pending:
        return
    for aisle_count, (left, back, right, front) in enumerate(aisles, 1):
        for i, (x, z, _, _, _, _, ex, ez) in enumerate(shapes):
            if x-ex < right and x+ex > left and z-ez < front and z+ez > back:
                pending.add(i)
        if 0 in pending:
            raise ValueError("A packing aisle covers the starter toy.")
        for spread in (8, 3, 0):
            rng = random.Random(17401)
            items = []
            for i in sorted(pending):
                variant, _, _, _, original_yaw = poses[i]
                yaw = (round(original_yaw / 90) * 90 + rng.uniform(-spread, spread)) % 360
                *_, ex, ez = box(variant, 0, 0, yaw)
                items.append((2 * ez, 2 * ex, i, yaw))
            items.sort(reverse=True)
            placed = {}
            for left, back, right, front in aisles[:aisle_count]:
                while items:
                    row_depth = items[0][0]
                    if back + row_depth > front:
                        break
                    x = left
                    next_row = []
                    for depth, width, i, yaw in items:
                        if x + width > right:
                            next_row.append((depth, width, i, yaw))
                            continue
                        variant, column, _, _, _ = poses[i]
                        cx = x + width / 2
                        cz = back + depth / 2 + rng.random() * (row_depth - depth)
                        if not ground_clear(i, *box(variant, cx, cz, yaw)):
                            next_row.append((depth, width, i, yaw))
                            continue
                        placed[i] = (variant, column, cx, cz, yaw)
                        x += width + .002
                    back += row_depth + .002
                    items = next_row
            if not items:
                for i, pose in placed.items():
                    poses[i] = pose
                return
    raise RuntimeError('Insufficient aisle space for the remaining ground contacts.')


def _repack_rows(poses, dims, rack_bodies, families):
    """Replace type-sorted packing rows with staggered, size-aware footprints."""
    half = [(w*.75, d*.75) for w, _, d in dims]
    plots = []
    for a, b, c, d in PACKING_AISLES:
        inside = [(t,x,z) for t,_,x,z,_ in poses if a < x < c and b < z < d]
        # A sorted repair band has many matching pairs on the same horizontal line.
        # A naturally mixed spill can contain an occasional aligned pair.
        aligned = sum(t == u and 0 < x-px < .55 and abs(z-pz) < .024
                      for t,x,z in inside for u,px,pz in inside)
        if aligned > .20 * len(inside):
            plots.append((a,b,c,d))
    if not plots:
        return poses

    ids = []
    for i, (t, _, x, z, yaw) in enumerate(poses):
        *_, ex, ez = _footprint(x,z,yaw,*half[t])
        if any(x+ex > a and x-ex < c and z+ez > b and z-ez < d for a,b,c,d in plots):
            ids.append(i)
    if 0 in ids:
        raise ValueError('A packing strip covers the starter toy.')
    available = partial(_available, _index_obstacles(rack_bodies))
    outside = set(range(len(poses))) - set(ids)
    for tilt in (10,6,3,0):
        rng = random.Random(93317)
        free = list(plots)
        near = defaultdict(list)
        radius = .72

        def key(family,x,z):
            return family, math.floor(x/radius), math.floor(z/radius)

        def nearby_matches(family,x,z):
            _, cx, cz = key(family,x,z)
            return sum((x-u)**2+(z-v)**2 < radius**2 for ix in range(cx-1,cx+2)
                       for iz in range(cz-1,cz+2) for u,v in near.get((family,ix,iz),()))

        for i in sorted(outside):
            t, _, x, z, _ = poses[i]
            near[key(families[t],x,z)].append((x,z))
        queue = sorted(ids,key=lambda i: -math.prod(half[poses[i][0]])*rng.uniform(.65,1.4))
        result = {}
        for i in queue:
            t, support = poses[i][:2]
            w, depth = half[t]
            jitter, flip = rng.uniform(-tilt,tilt), 180*rng.randrange(2)
            candidates = []
            for turn in (0,90):
                yaw = (flip+turn+jitter) % 360
                *_, ex, ez = _footprint(0,0,yaw,w+.001,depth+.001)
                for a,b,c,d in free:
                    sx, sz = c-a-2*ex-.001, d-b-2*ez-.001
                    if min(sx,sz) < 0:
                        continue
                    x = a+ex+.0005 if rng.randrange(2) else c-ex-.0005
                    z = b+ez+.0005 if rng.randrange(2) else d-ez-.0005
                    candidates.append((min(sx,sz)+rng.uniform(0,.004), max(sx,sz), x,z,yaw,ex,ez))
            # Favour close fits, then penalize neighbours of the same family.
            candidates = sorted(candidates)[:64]
            candidates.sort(key=lambda v: v[0]+.115*nearby_matches(families[t],v[2],v[3]))
            for _, _, x,z,yaw,ex,ez in candidates:
                if _ground_clear(available,i,*_footprint(x,z,yaw,w+.001,depth+.001)):
                    break
            else:
                break
            near[key(families[t],x,z)].append((x,z))
            result[i] = t,support,x,z,yaw
            x0,z0,x1,z1 = x-ex-.0005,z-ez-.0005,x+ex+.0005,z+ez+.0005
            kept, splits = [], []
            for a,b,c,d in free:
                if c <= x0 or a >= x1 or d <= z0 or b >= z1:
                    kept.append((a,b,c,d))
                    continue
                if x0 > a: splits.append((a,b,x0,d))
                if x1 < c: splits.append((x1,b,c,d))
                if z0 > b: splits.append((a,b,c,z0))
                if z1 < d: splits.append((a,z1,c,d))
            # Prune contained rectangles and strips narrower than the smallest toy.
            splits = [r for r in splits if min(r[2]-r[0],r[3]-r[1]) >= .18]
            splits.sort(key=lambda r: -(r[2]-r[0])*(r[3]-r[1]))
            for a,b,c,d in splits:
                if not any(e <= a and f <= b and g >= c and h >= d for e,f,g,h in kept):
                    kept.append((a,b,c,d))
            free = kept
        if len(result) == len(ids):
            for i, pose in result.items():
                poses[i] = pose
            return poses
    raise RuntimeError('Cannot stagger the packed aisles.')


def _mix_ground(poses, dims, rack_bodies, families, radius, mix_start=False):
    """Break up same-family chains while retaining toy IDs and the starter pickup."""
    widths = [d[0] * .75 for d in dims]
    depths = [d[2] * .75 for d in dims]
    family = [families[p[0]] for p in poses]
    pitch = max(radius, max(math.hypot(w, d) for w, d in zip(widths, depths)) * 2 + .002)
    bins = defaultdict(list)

    def cell(x, z):
        return math.floor(x / pitch), math.floor(z / pitch)

    def neighbors(x, z):
        a, b = cell(x, z)
        for u in range(a - 1, a + 2):
            for v in range(b - 1, b + 2):
                yield from bins.get((u, v), ())

    available = partial(_available, _index_obstacles(rack_bodies))
    rng = random.Random(631709)
    adjacent = [[] for _ in poses]
    for i, (_, _, x, z, _) in enumerate(poses):
        for j in neighbors(x, z):
            if family[i] == family[j] and (x-poses[j][2])**2 + (z-poses[j][3])**2 < radius**2:
                adjacent[i].append(j)
                adjacent[j].append(i)
        bins[cell(x, z)].append(i)
    # Free the most crowded positions first, leaving harmless singles and pairs in place.
    # An in-place bake can move the start without rerolling unrelated piles.
    # Only move toys in the new capsule, pickup lane or starter footprint.
    moving = set()
    for i, (t, _, x, z, yaw) in enumerate(poses):
        if not i or abs(x - SPAWN[0]) > 1.1 or not SPAWN[1]-1.1 < z < STARTER[1]+1.1:
            continue
        shape = _footprint(x, z, yaw, widths[t], depths[t])
        if not _ground_clear(available, i, *shape):
            moving.add(i)
    degree = list(map(len, adjacent))
    for level in range(max(degree, default=0), 1, -1):
        for i in range(1, len(poses)):
            if degree[i] != level:
                continue
            moving.add(i)
            degree[i] = 0
            for j in adjacent[i]:
                degree[j] -= 1
    if degree[0] > 1:
        moving.update([j for j in adjacent[0] if j not in moving][1:])
    if not moving:
        return poses

    bins.clear()
    paired = set()
    shapes = [None] * len(poses)
    for i, (t, _, x, z, yaw) in enumerate(poses):
        if i in moving:
            continue
        shapes[i] = _footprint(x, z, yaw, widths[t], depths[t])
        bins[cell(x, z)].append(i)
        if any(j not in moving for j in adjacent[i]):
            paired.add(i)
    ids = sorted(moving)
    vacancies = [poses[i] for i in ids]
    # Larger shapes get an earlier choice of holes, with random tie-breaking across the whole shop.
    ids.sort(key=lambda i: -(widths[poses[i][0]] * depths[poses[i][0]]) * rng.uniform(.85, 1.15))
    for i in ids:
        t, support = poses[i][:2]
        for attempt in range(180000):
            former, _, x, z, yaw = rng.choice(vacancies)
            if attempt < 120 and families[former] == family[i]:
                continue
            # Start inside an existing spill. Widen the search into the surrounding aisle as it fills.
            spread = .035 if attempt < 120 else .65 if attempt < 1200 else 2.5
            x += rng.uniform(-spread, spread)
            z += rng.uniform(-spread, spread)
            if attempt >= 2000:
                x = rng.uniform(ROOM[0], ROOM[2])
                z = rng.uniform(ROOM[1], ROOM[3])
            yaw = (yaw + rng.uniform(-16, 16)) % 360 if attempt < 120 else rng.uniform(0, 360)
            if attempt >= 120 and attempt % 2:
                anchor = rng.randrange(len(poses))
                other = shapes[anchor]
                if other is None:
                    continue
                ax, az, u, v, hx, hz, _, _ = other
                if rng.randrange(2):
                    u, v, hx, hz = -v, u, hz, hx
                turn = rng.randrange(4) * 90 + rng.uniform(-8, 8)
                yaw = (math.degrees(math.atan2(-v, u)) + turn) % 360
                a = math.radians(turn)
                gap = hx + widths[t]*abs(math.cos(a)) + depths[t]*abs(math.sin(a)) + .0015
                if rng.randrange(2):
                    gap = -gap
                slide = rng.uniform(-hz, hz)
                x, z = ax + u*gap - v*slide, az + v*gap + u*slide
            # Reuse the previous spawn and panda vacancies first during a migration.
            if mix_start and attempt < 400:
                x, z, yaw = (-6.9, 30.35, 0.) if attempt % 2 == 0 else (-6.72, 33.12, 184.)
                if attempt > 1:
                    x += rng.uniform(-.24, .24)
                    z += rng.uniform(-.24, .24)
                    yaw = rng.randrange(4) * 90
            shape = _footprint(x, z, yaw, widths[t] + .0003, depths[t] + .0003)
            if not _ground_clear(available, i, *shape):
                continue
            match = None
            for j in neighbors(x, z):
                other = shapes[j]
                if overlaps(shape, other):
                    break
                if family[j] == family[i] and (x-other[0])**2 + (z-other[1])**2 < radius**2:
                    if match is not None or j in paired:
                        break
                    match = j
            else:
                if match is not None:
                    paired.update((i, match))
                poses[i] = t, support, x, z, yaw
                shapes[i] = shape
                bins[cell(x, z)].append(i)
                break
        else:
            raise RuntimeError(f'Could not find a clear mixed ground position for toy {i}.')
    return poses


def rebuild(source, *, mix_existing=False):
    header = struct.Struct('<4siii')
    toy = struct.Struct('<BHfff')
    if len(source) < header.size:
        raise ValueError('Missing CPS1 floor header.')
    magic, variants, rack_count, stock_count = header.unpack_from(source)
    if magic != b'CPS1' or variants != 25 or not 0 < rack_count <= 255 or not 6600 <= stock_count <= 7000:
        raise ValueError('Expected Floor 1 with 25 variants and 6,600 to 7,000 toy records.')
    position = header.size
    dims = []
    names = []
    try:
        for _ in range(25):
            length = source[position]
            names.append(source[position+1:position+1+length].decode('utf-8'))
            position += 1 + length
            dims.append(struct.unpack_from('<3f', source, position))
            position += 12
            for _ in range(3):
                _, slots = struct.unpack_from('<HH', source, position)
                position += 4 + 16 * slots
    except (IndexError, struct.error) as exc:
        raise ValueError('Truncated floor variant or slot metadata.') from exc
    rack_bodies = []
    for _ in range(rack_count):
        kind, x, z, yaw = struct.unpack_from('<Bfff', source, position)
        position += struct.calcsize('<Bfff')
        w, d = (1.601, .631) if kind == 2 else (2.793, 1.265)
        angle = math.radians(yaw)
        hx = (abs(math.cos(angle)) * w + abs(math.sin(angle)) * d) / 2
        hz = (abs(math.sin(angle)) * w + abs(math.cos(angle)) * d) / 2
        rack_bodies.append(tuple(round(v, 5) for v in (x-hx, z-hz, x+hx, z+hz)))
    if len(source) != position + stock_count * toy.size:
        raise ValueError('Unexpected CPS1 record length.')
    order = source[position::toy.size]
    if any(kind >= 25 for kind in order):
        raise ValueError('Toy record references an unknown variant.')
    if mix_existing:
        poses = list(toy.iter_unpack(source[position:]))
        if any(p[1] != i for i, p in enumerate(poses)):
            raise ValueError('Mixing in place requires a baked single-layer floor.')
        if names[poses[0][0]] != 'Mochi Panda':
            raise ValueError('The first toy should be Mochi Panda.')
        poses[0] = (*poses[0][:2], *STARTER)
    else:
        poses = make_piles(dims, [order.count(t) for t in range(25)], order, rack_bodies)
    families = [n.split()[-1] if n.endswith((' Ruby', ' Starberry', ' Truffle')) else n for n in names]
    poses = _repack_rows(poses, dims, rack_bodies, families)
    # Use the same precision as the Unity floor when checking consecutive spacing passes.
    for radius in (.60, .68):
        poses = [toy.unpack(toy.pack(*pose)) for pose in poses]
        poses = _mix_ground(poses, dims, rack_bodies, families, radius, mix_existing)
    return source[:position] + b''.join(toy.pack(*pose) for pose in poses)


def main():
    parser = argparse.ArgumentParser(description='Rebuild the ground-only Floor 1 layout and print its checksum.')
    default_floor = Path(__file__).resolve().parents[1] / 'Assets/CatPanda/Resources/CatPanda/Floor1.bytes'
    parser.add_argument('--floor', type=Path, default=default_floor, help='Source CPS1 Floor1.bytes')
    parser.add_argument('--output', type=Path, help='Write the rebuilt bytes to this path. Omit it for a read-only check.')
    parser.add_argument('--mix-existing', action='store_true', help='Redistribute groups in an existing ground bake.')
    args = parser.parse_args()
    temporary = None
    try:
        source = args.floor.read_bytes()
        rebuilt = rebuild(source, mix_existing=args.mix_existing)
        if args.output is not None:
            with tempfile.NamedTemporaryFile(dir=args.output.parent, prefix=args.output.name + '.', delete=False) as stream:
                temporary = Path(stream.name)
                stream.write(rebuilt)
            temporary.replace(args.output)
        print('Floor 1 SHA-256', hashlib.sha256(rebuilt).hexdigest())
        print('Matches input:', source == rebuilt)
    except (OSError, ValueError, RuntimeError) as exc:
        parser.exit(1, str(exc) + chr(10))
    finally:
        if temporary is not None:
            temporary.unlink(missing_ok=True)


if __name__ == '__main__':
    main()
