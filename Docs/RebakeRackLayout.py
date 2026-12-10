"""Rebuild Floor 1's wall racks, island bins and display slots from a CPS1 file.

Run with Python 3.10+ (standard library only). With no --output, the command
prints the hash and compares the result to the supplied floor. All 6,600 loose
toy records are preserved. For revised fixture footprints, use these commands from the Unity project root
in PowerShell. Bare calls without an output file only compare the result.

    $floor = 'Assets/CatPanda/Resources/CatPanda/Floor1.bytes'
    $guide = 'Assets/CatPanda/Resources/CatPanda/Floor1Guide.bytes'
    python Docs/RebakeRackLayout.py --floor $floor --output $floor
    python Docs/RebakeFloorPiles.py --floor $floor --output $floor
    python Docs/RebakeRackGuide.py --floor $floor --output $guide

Finally open Unity and use Tools > Cat Panda > Bake loose toy poses to rebuild
Floor1Poses.bytes for the revised mesh clearances. In batch mode the corresponding
entry point is CatPanda.Editor.PandaPilePoseBaker.Build. Ground rebaking requires
NumPy. This geometry and quota tool, and the walking-grid tool, use only the
standard library. After changing the allocation, rerun the full 6,600-sort and
route acceptance checks.
"""
import argparse
from collections import Counter
from io import BytesIO
from pathlib import Path
from tempfile import NamedTemporaryFile
import hashlib
import struct

# Each tuple gives display points per fixture and fixture count for (wall, island,
# tall). Zero means the SKU cannot claim that profile. The two showcase racks use
# the same 90 Mochi Panda and 40 Blue Starberry points as the opening scene.
FORMAT = [
    ('Berry Bun', (0, 0), (81, 1), (0, 0)),
    ('Blueberry Dino', (80, 1), (0, 0), (0, 0)),
    ('Bubbles Fish', (0, 0), (0, 0), (52, 3)),
    ('Cleo Kitten', (268, 3), (0, 0), (52, 3)),
    ('Unicorn Kitten', (160, 3), (0, 0), (0, 0)),
    ('Maple Tabby', (0, 0), (81, 1), (0, 0)),
    ('Miso Tabby', (168, 5), (0, 0), (0, 0)),
    ('Mochi Panda', (90, 1), (0, 0), (0, 0)),
    ('Peaches', (0, 0), (0, 0), (32, 2)),
    ('Lime Pip', (0, 0), (0, 0), (32, 2)),
    ('Pippin Penguin', (0, 0), (81, 1), (0, 0)),
    ('Rosie Bunny', (208, 4), (0, 0), (0, 0)),
    ('Scarlet Ruby', (120, 1), (0, 0), (0, 0)),
    ('Teal Ruby', (120, 1), (0, 0), (0, 0)),
    ('Violet Ruby', (120, 1), (0, 0), (0, 0)),
    ('Saffron Cub', (108, 1), (0, 0), (0, 0)),
    ('Blue Starberry', (0, 0), (0, 0), (40, 1)),
    ('Green Starberry', (0, 0), (108, 1), (0, 0)),
    ('Sunny Star', (220, 3), (141, 1), (56, 3)),
    ('Sprinkle Taffy', (0, 0), (0, 0), (36, 3)),
    ('Tom Cat', (216, 4), (0, 0), (0, 0)),
    ('Lilac Truffle', (0, 0), (54, 1), (0, 0)),
    ('Caramel Truffle', (0, 0), (54, 1), (0, 0)),
    ('Sky Truffle', (0, 0), (54, 1), (0, 0)),
    ('Ube Octopus', (72, 1), (0, 0), (0, 0)),
]
# Original double-precision FBX extents; CPS1 stores the rounded float32 values.
MODEL_DIMENSIONS = [
    (0.2906650900840759, 0.2290628081291668, 0.24046470239861295),
    (0.19188465923070908, 0.31143129004027187, 0.4332650786569382),
    (0.16299723088741302, 0.1535611908380319, 0.25744237162647676),
    (0.21107332408428192, 0.3042135942823834, 0.13969892676240425),
    (0.22508499771356583, 0.2924227917003548, 0.19941972755144288),
    (0.21104644984006882, 0.2896663997569982, 0.29356695609623307),
    (0.24514228850603104, 0.29548046173517084, 0.17857739093483788),
    (0.2611520141363144, 0.330063964877156, 0.22037013548068407),
    (0.2695649713277817, 0.2132212656945896, 0.22585780913163805),
    (0.28552408516407013, 0.2132212817199997, 0.21485318411190887),
    (0.29042288661003113, 0.2804147568888014, 0.2356025774046932),
    (0.20454169064760208, 0.3240154086080179, 0.16166923268970196),
    (0.29135817289352417, 0.3156094456208616, 0.20464037248488487),
    (0.2885652482509613, 0.3111983621623739, 0.20482903616186204),
    (0.28876177966594696, 0.3111983425788882, 0.2035751406406131),
    (0.2431637942790985, 0.3023618430603239, 0.23937224381890154),
    (0.23037102073431015, 0.2954804867455584, 0.201111693974226),
    (0.23037102073431015, 0.2954804867455584, 0.201111693974226),
    (0.2880893349647522, 0.2617736249413496, 0.12118726248369562),
    (0.2734024375677109, 0.21322129603154372, 0.23360067738682314),
    (0.2311868518590927, 0.3178404425225645, 0.14459813811872413),
    (0.321438267827034, 0.24114084490094756, 0.24958057768074443),
    (0.3249821215867996, 0.24379940798897073, 0.252332188861227),
    (0.3249821215867996, 0.24379940798897073, 0.252332188861227),
    (0.3277188688516617, 0.21580088816131657, 0.28139948571951023),
]

WALL, ISLAND, TALL = range(3)
WIDTH = (2.793, 2.793, 1.601)
DEPTH = (1.265, 1.265, 0.631)
GAP = 0.007
EDGE = 0.006


def fixture_run(start, profiles, gap):
    """Step along a wall, preserving physical rack widths and visible seams."""
    cursor = start
    for profile in profiles:
        yield profile, cursor + WIDTH[profile] / 2
        cursor += WIDTH[profile] + gap


def fixtures():
    """Return (profile, center x, center z, yaw) in the shop's stable rack order."""
    result = []
    def wall(back, direction, positions):
        nx, nz, yaw = direction
        for profile, along in positions:
            x, z = (back, along) if nx else (along, back)
            result.append((profile, x + nx * DEPTH[profile] / 2, z + nz * DEPTH[profile] / 2, yaw))
    south, east, north, west = (0, 1, 0), (-1, 0, -90), (0, -1, 180), (1, 0, 90)
    wall(0.90, south, [(WALL, x) for x in (-4.20, -1.25, 1.70, 4.65, 7.60)])
    wall(1.22, south, [(TALL, 9.94), (TALL, 11.66), (TALL, -11.67)])
    wall(13.85, east, [(WALL, 4.08)])
    wall(13.85, east, fixture_run(11.08, [TALL]*3 + [WALL]*3 + [TALL]*2 + [WALL]*3, 0.066))
    wall(37.50, north, fixture_run(-25.30, [TALL]*2 + [WALL]*3, 0.055))
    wall(37.50, north, fixture_run(-11.98, [WALL]*3 + [TALL]*3 + [WALL]*3, 0.11))
    wall(-14.0, west, [(WALL, z) for z in (3.30, 6.25, 9.20, 12.15, 15.10)] + [(TALL, 17.50)])
    wall(19.28, south, fixture_run(-25.30, [WALL]*3 + [TALL], 0.17))
    wall(-25.955, west, [(TALL, 21.93), (TALL, 35.06)])
    for x, z in ((-5.9, 13), (5.6, 14.9), (-6.9, 28.4), (4, 31.9)):
        for sign in (-1, 1):
            result.append((ISLAND, x + sign * 1.4665, z, 0))
    return result


def pack_rows(width, depth, toy_width, toy_depth):
    """Fit parallel rows with two possible toy headings on a single measured deck."""
    best, best_score = [], (-1, -1)
    for transposed in (False, True):
        along, across = (depth, width) if transposed else (width, depth)
        a, b = (toy_depth, toy_width) if transposed else (toy_width, toy_depth)
        def fit(span, extent):
            return int((span - 2 * EDGE + GAP) / (extent + GAP))
        n_forward, n_side = fit(along, a), fit(along, b)
        for forward_rows in range(fit(across, b) + 1):
            for side_rows in range(fit(across, a) + 1):
                used = forward_rows * (b + GAP) + side_rows * (a + GAP) - GAP
                score = (n_forward * forward_rows + n_side * side_rows, n_forward * forward_rows)
                if used > across - 2 * EDGE or score <= best_score:
                    continue
                pts, cursor = [], -used / 2
                for rows, n, w, d, yaw in ((forward_rows, n_forward, a, b, 0), (side_rows, n_side, b, a, 90)):
                    for _ in range(rows):
                        for i in range(n):
                            x = (i - (n - 1) / 2) * (w + GAP)
                            z = cursor + d / 2
                            pts.append((z, x, yaw) if transposed else (x, z, yaw))
                        cursor += d + GAP
                best, best_score = pts, score
    return best



def original_template(profile, size):
    # Recreate the original 10mm grid, including its stored order. This allows
    # the builder to repair templates independently of the source slot payload.
    w, h, d = size
    def axis(length, footprint):
        count = int((length - .01) / (footprint + .01))
        return [(i - (count - 1) / 2) * (footprint + .01) for i in range(count)]
    if profile == TALL:
        return [(x, base + h / 2, .046 + z, 0)
                for base, headroom in zip((.241, .588, .949, 1.291), (.311, .326, .306, .428))
                if h + .01 <= headroom
                for z in axis(.492, d) for x in axis(1.369, w)]
    height, limit = (2.10, 4) if profile == WALL else (1.68, 3)
    layers = min(limit, int((height - .78) / (h + .003)))
    points = []
    for layer in range(layers):
        for span, center in ((.800, -.857), (.880, .019), (.770, .872)):
            xs, zs = axis(span, w), axis(.969, d)
            turned_x, turned_z = axis(span, d), axis(.969, w)
            angle = 0
            if len(turned_x) * len(turned_z) > len(xs) * len(zs):
                xs, zs, angle = turned_x, turned_z, 90
            for z in zs:
                for x in xs:
                    points.append((center + x, .78 + (layer + .5) * h + layer * .003, z, angle))
    return points


def full_template(profile, size):
    """Build a 1x slot template from the measured original bin compartments or tall shelf decks."""
    w, h, d = size
    if profile == TALL:
        points = []
        for base, ceiling in zip((.241, .5876, .9493, 1.2912), (.5518, .9136, 1.2554, 1.7193)):
            if base + h + .005 <= ceiling:
                for x, z, yaw in pack_rows(1.3695, .4915, w, d):
                    points.append((.00355 + x, base + .0001 + h / 2, .03375 + z, yaw))
        return points
    deck = [(center + x, z, yaw) for center, span in ((-.85685, .8009), (.0192, .8806), (.8719, .7708))
            for x, z, yaw in pack_rows(span, .9698, w, d)]
    height, limit = (2.10, 4) if profile == WALL else (1.68, 3)
    layers = min(limit, int((height - .7797 + .003) / (h + .003)))
    return [(x, .77975 + (i + .5) * h + i * .003, z, yaw)
            for i in range(layers) for x, z, yaw in deck]


def build_floor(data):
    source, result = BytesIO(data), BytesIO()
    def read(fmt):
        record = struct.Struct('<' + fmt)
        return record.unpack(source.read(record.size))
    def write(fmt, *values):
        result.write(struct.pack('<' + fmt, *values))
    magic, n_types, old_fixtures, count = read('4siii')
    if (magic, n_types, count) != (b'CPS1', len(FORMAT), 6600) or old_fixtures not in (46, 54):
        raise ValueError('Expected the 25-variant Floor 1 CPS1 file with 46 or 54 fixtures.')
    racks = fixtures()
    write('4siii', magic, n_types, len(racks), count)
    totals = {}
    for variant, (expected, *quota) in enumerate(FORMAT):
        length, = read('B')
        name = source.read(length)
        if name.decode() != expected:
            raise ValueError(f'Unexpected source toy at index {variant}: {name!r}')
        size = read('3f')
        write('B', length)
        result.write(name)
        write('3f', *size)
        totals[variant] = sum(cap * uses for cap, uses in quota)
        for profile, (cap, uses) in enumerate(quota):
            _, input_capacity = read('HH')
            source.seek(input_capacity * 16, 1)
            dims = MODEL_DIMENSIONS[variant]
            if struct.pack('<3f', *size) != struct.pack('<3f', *dims):
                raise ValueError(f'{expected} was resized; measure the model and revalidate the slots.')
            points = original_template(profile, dims)
            if not uses:
                cap = len(points)
            elif cap > len(points):
                points = full_template(profile, size)
            if cap > len(points):
                raise ValueError(f'{expected} exceeds the available physical deck space.')
            write('HH', uses, cap)
            for point in points[:cap]:
                write('4f', *point)
    source.seek(13 * old_fixtures, 1)
    stock = source.read()
    if len(stock) != count * 15 or Counter(stock[::15]) != totals:
        raise ValueError('The 6,600 stock IDs do not match the approved variant totals.')
    for pose in racks:
        write('Bfff', *pose)
    result.write(stock)
    return result.getvalue()


if __name__ == '__main__':
    default = Path(__file__).resolve().parents[1] / 'Assets/CatPanda/Resources/CatPanda/Floor1.bytes'
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--floor', type=Path, default=default, help='Existing CPS1 floor to use as input.')
    parser.add_argument('--output', type=Path, help='Write an updated floor here. Omit for verification only.')
    args = parser.parse_args()
    before = args.floor.read_bytes()
    after = build_floor(before)
    print('Floor 1 SHA-256', hashlib.sha256(after).hexdigest())
    print('Matches input:', before == after)
    if args.output:
        with NamedTemporaryFile(dir=args.output.parent, prefix=args.output.name + '.', delete=False) as f:
            f.write(after)
            temporary = Path(f.name)
        try:
            temporary.replace(args.output)
        finally:
            temporary.unlink(missing_ok=True)
