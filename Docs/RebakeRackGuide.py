"""Rebuild the Floor 1 walk mask from the shipping rack layout and static shop bounds."""
import argparse
import hashlib
import math
import struct
from io import BytesIO
from pathlib import Path

# World X/Z footprints sampled from the authored shop at controller height.
# Update these bounds and the L-shaped perimeter if the shop geometry changes.
STATIC_FOOTPRINTS = [['Collider_1 (7)', -27.4608972, 37.69032, 15.3808972, 40.18968],
 ['Collider_1 (11)', -27.0696635, 23.1230802, -24.5703365, 24.4969198],
 ['Collider_1 (5)', -13.3915299, -1.139637, -11.9416701, 1.183237],
 ['Collider_1 (2)', 13.8140828, 7.1479447, 13.9999172, 7.7406553],
 ['Collider_1 (4)', -14.0363972, -2.35968, 28.8053972, 0.13968],
 ['Collider_1 (12)', -13.4769186, 36.6003371, -12.1030814, 39.0996629],
 ['Collider_1 (8)', -28.5696787, 17.478948, -26.0703213, 38.167252],
 ['Collider_1', -26.7773585, -0.705717, -14.1926415, 19.035717],
 ['Collider_1 (1)', 13.9878376, -0.610075, 16.4871624, 37.481675],
 ['Collider_1 (10)', -27.0696635, 32.1599802, -24.5703365, 33.5338198],
 ['Collider_1 (6)', 11.5350701, -1.141437, 12.9849299, 1.181437],
 ['Collider_1 (13)', 11.7830814, 36.6003371, 13.1569186, 39.0996629],
 ['Collider_1 (3)', 13.8140828, 9.3426447, 13.9999172, 9.9353553],
 ['Collider_1 (9)', -28.2996689, 24.3227745, -25.8003311, 32.5866255],
 ['Pillar', -2.7669611, 19.9014912, -1.5952787, 20.9210682],
 ['Pillar.001', -2.7669612, 8.2608214, -1.5952789, 9.2803983],
 ['Pillar.002', -26.1036014, 23.1481467, -25.0840244, 24.3198289],
 ['Pillar.003', -26.1036014, 32.1943203, -25.0840244, 33.3660026],
 ['Pillar.004', 4.9420739, 27.8805962, 6.1137562, 28.9001732],
 ['Panda_Rack_1', -11.2247022, 21.5844915, -8.4322215, 22.8485942],
 ['Panda_Rack_2', -13.2960059, 21.7612063, -11.6955921, 22.3913645],
 ['Berry | frosted plush bun', -9.4229981, 23.5275541, -9.1387761, 23.7597525],
 ['Blueberry_Dino • 700 tris • wool', -8.137219, 23.5507945, -7.9677929, 23.8159806],
 ['Bubbles | lagoon fish plush', -12.8382374, 23.5769676, -12.8146126, 23.6144893],
 ['Cleo | floppy-eared kitten plush', -9.6819175, 23.5936879, -9.4708441, 23.7281596],
 ['Lumi | pastel unicorn kitten plush', -9.9889953, 23.5727067, -9.7752125, 23.7606694],
 ['Maple | bow-tie tabby plush', -10.3089896, 23.4932491, -10.0979432, 23.7868161],
 ['Miso | silver tabby kitten', -11.6061074, 23.5677597, -11.3609651, 23.7389401],
 ['Mochi | small panda plush', -7.0560414, 23.571848, -6.7948894, 23.7800165],
 ['Peaches | apricot-eared plush', -12.4784885, 23.5383437, -12.2104498, 23.7552047],
 ['Pip | little lime plush', -8.7742145, 23.5512799, -8.5128206, 23.7377745],
 ['Pippin | fluffy penguin', -7.3715813, 23.53276, -7.0842257, 23.7589772],
 ['Rosie | pink bunny plush', -7.9090518, 23.5845469, -7.7045101, 23.7431599],
 ['Ruby | racing-hood red panda', -11.015284, 23.5629769, -10.7239258, 23.7676172],
 ['Ruby | racing-hood red panda.001', -13.1993857, 23.5637212, -12.9108204, 23.7672664],
 ['Ruby | racing-hood red panda.003', -13.5081875, 23.5499633, -13.2194257, 23.7535384],
 ['Saffron | spotted cub plush', -8.4510776, 23.5679221, -8.2079138, 23.7690105],
 ['Starberry | hooded red panda', -7.6413665, 23.5799256, -7.4109955, 23.7535675],
 ['Starberry | hooded red panda.001', -12.1754494, 23.5799256, -11.9450784, 23.7535675],
 ['Sunny | star plush', -9.1019186, 23.5889331, -8.8138293, 23.7087742],
 ['Taffy | pink sprinkle plush', -11.9038789, 23.5316041, -11.6504434, 23.7586281],
 ['Tom | blue cat plush', -12.6829134, 23.5930088, -12.5011328, 23.7281048],
 ['Truffle | round lilac pup', -11.3448543, 23.5337862, -11.0256085, 23.7833668],
 ['Truffle | round lilac pup.001', -13.8291946, 23.5325639, -13.5064291, 23.7848961],
 ['Truffle | round lilac pup.002', -14.2422014, 23.5325639, -13.9194359, 23.7848961],
 ['Ube | little purple octopus', -10.6324944, 23.546209, -10.4241983, 23.7351549]]


def rack_footprints(floor):
    stream = BytesIO(floor)
    magic, types, rack_count, toys = struct.unpack('<4siii', stream.read(16))
    if magic != b'CPS1' or types != 25 or not 0 < rack_count <= 255 or not 6600 <= toys <= 7000:
        raise ValueError('Expected the Floor 1 CPS1 layout.')
    for _ in range(types):
        name_length = stream.read(1)[0]
        stream.seek(name_length + 12, 1)
        for _ in range(3):
            _, slots = struct.unpack('<HH', stream.read(4))
            stream.seek(16 * slots, 1)
    for _ in range(rack_count):
        kind, x, z, yaw = struct.unpack('<Bfff', stream.read(13))
        w, d = (1.601, .631) if kind == 2 else (2.793, 1.265)
        angle = math.radians(yaw)
        dx = (abs(math.cos(angle)) * w + abs(math.sin(angle)) * d) / 2
        dz = (abs(math.sin(angle)) * w + abs(math.cos(angle)) * d) / 2
        yield x - dx, z - dz, x + dx, z + dz


def make_mask(floor):
    width, height = 162, 150
    x0, z0, pitch = -26.25, .5, .25
    margin = .30 + pitch * math.sqrt(2) / 2
    blockers = [row[1:] for row in STATIC_FOOTPRINTS] + list(rack_footprints(floor))
    bits = bytearray((width * height + 7) // 8)
    for j in range(height):
        z = z0 + j * pitch
        for i in range(width):
            x = x0 + i * pitch
            if not (-26.07 + margin <= x <= 13.85 - margin and .90 + margin <= z <= 37.50 - margin):
                continue
            if x < -14 + margin and z < 19.28 + margin:
                continue
            if any(a - margin <= x <= c + margin and b - margin <= z <= d + margin for a, b, c, d in blockers):
                continue
            pos = j * width + i
            bits[pos // 8] |= 1 << (pos % 8)
    return struct.pack('<HHfff', width, height, x0, z0, pitch) + bits


if __name__ == '__main__':
    resources = Path(__file__).resolve().parents[1] / 'Assets/CatPanda/Resources/CatPanda'
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--floor', type=Path, default=resources / 'Floor1.bytes')
    parser.add_argument('--output', type=Path, help='Write the new mask; default prints verification only.')
    args = parser.parse_args()
    data = make_mask(args.floor.read_bytes())
    print('Walk mask SHA-256', hashlib.sha256(data).hexdigest())
    existing = args.floor.with_name('Floor1Guide.bytes')
    if existing.exists():
        print('Matches installed mask:', existing.read_bytes() == data)
    if args.output:
        args.output.write_bytes(data)
