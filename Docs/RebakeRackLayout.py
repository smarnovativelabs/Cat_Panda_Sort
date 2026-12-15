"""Rebuild Floor 1's vertical racks and front-facing display slots from a CPS1 file.

Run from the Unity project root. The original toy IDs retain their types. New
copies are appended to fill the last shelf of each type. Existing ground poses
are kept when they still clear the moved fixtures.

    python Docs/RebakeRackLayout.py --output Assets/CatPanda/Resources/CatPanda/Floor1.bytes
    python Docs/RebakeRackGuide.py --output Assets/CatPanda/Resources/CatPanda/Floor1Guide.bytes

Rebuild Floor1Poses.bytes with Tools > Cat Panda > Bake loose toy poses. The
offline ground bake requires NumPy. Omit --output for a read-only comparison.
"""
import argparse
from collections import Counter
from io import BytesIO
from pathlib import Path
from tempfile import NamedTemporaryFile
import hashlib
import math
import struct

from RebakeRackGuide import STATIC_FOOTPRINTS, rack_footprints

# Rack-local +Z faces the aisle. Seats are ordered as seen by the player.
TALL = 2
WIDTH = 1.601
DEPTH = .631
WALL_GAP = .020
DECKS = ((1.2912, 1.7193), (.9493, 1.2554), (.5876, .9136), (.2410, .5518))
# Match PandaFloor.RackScale. Leave 1 mm above the toy on the shortest deck.
MAX_SHELF_HEIGHT = .305


def fixtures():
    racks = []

    def wall(count, start, face, yaw, gap=.075):
        # Face is the aisle-side edge of the visible skirting, in world space.
        back = face + (WALL_GAP if yaw in (0, 90) else -WALL_GAP)
        for i in range(count):
            along = start + WIDTH / 2 + i * (WIDTH + gap)
            if yaw == 0:
                x, z = along, back + DEPTH / 2
            elif yaw == 180:
                x, z = along, back - DEPTH / 2
            elif yaw == 90:
                x, z = back + DEPTH / 2, along
            else:
                x, z = back - DEPTH / 2, along
            racks.append((TALL, x, z, yaw))

    wall(10, -5.60, .14442, 0, .085)
    wall(10, 1.94, -14.18801, 90, .085)
    wall(6, -25.25, 19.03856, 0, .085)
    wall(7, -25.25, 37.68709, 180, .085)
    wall(14, -11.95, 37.68709, 180, .055)
    wall(16, 11.08, 13.96109, -90, .010)
    wall(3, 1.4, 13.96109, -90)
    wall(1, -11.87, .14442, 0)
    wall(1, 21.2, -25.97523, 90)
    wall(1, 34.3, -25.97523, 90)
    for name, x0, z0, x1, z1 in STATIC_FOOTPRINTS:
        if name in ('Pillar', 'Pillar.001', 'Pillar.004'):
            x = (x0 + x1) / 2
            racks.append((TALL, x, z0 - DEPTH / 2, 180))
            racks.append((TALL, x, z1 + DEPTH / 2, 0))

    # Each run has two shelves back-to-back per X position. Breaks open the
    # cross-aisles and leave the initial pickup and inner pillars accessible.
    runs = (
        (4.5, ((-10.75, 4), (-2.305, 4), (6.14, 3))),
        (8.7, ((-10.75, 4), (1.25, 4))),
        (12.9, ((-10.75, 4), (-2.305, 4), (6.14, 3))),
        (17.1, ((-10.75, 4), (1.25, 4))),
        (21.3, ((1.25, 4),)),
        (25.5, ((-21.95, 4), (-4.15, 4))),
        (29.7, ((-23.15, 4), (-14.705, 2), (-3.25, 4))),
        (33.9, ((-21.95, 4), (-3.25, 4), (5.195, 4))),
    )
    for z, banks in runs:
        for first_x, count in banks:
            for i in range(count):
                x = first_x + i * 1.68
                racks.append((TALL, x, z - .33, 180))
                racks.append((TALL, x, z + .33, 0))
    return racks


def seats(center, span, extent, count):
    if count < 2:
        return [center] if count else []
    pitch = min((span - extent - .005) / (count - 1), extent + .06)
    return [center + (i - (count - 1) / 2) * pitch for i in range(count)]


def shelf_slots(size):
    width, height, depth = size
    # Keep the original capacity used by saved rack assignments and the stock budget.
    columns = int(1.3695 / (width + .005))
    rows = int(.4915 / (depth + .005))
    capacity = columns * rows * sum(base + height + .0011 <= ceiling for base, ceiling in DECKS)
    if not capacity:
        return []

    # Fit tall models to every deck, spreading the same stock over centred rows.
    scale = min(1, MAX_SHELF_HEIGHT / height)
    per_deck, extra = divmod(capacity, len(DECKS))
    points = []
    for i, (base, _) in enumerate(DECKS):
        count = per_deck + (i < extra)
        if not count:
            continue
        row_count = math.ceil(count / columns)
        per_row, remainder = divmod(count, row_count)
        y = base + .0001 + height * scale / 2
        for j, z in enumerate(seats(.03375, .4915, depth * scale, row_count)):
            xs = seats(.00355, 1.3695, width * scale, per_row + (j < remainder))
            points.extend((x, y, z, 0) for x in reversed(xs))
    return points


def stock_clears_fixtures(layout, stock, sizes):
    from RebakeFloorPiles import _available, _index_obstacles
    obstacles = _index_obstacles(list(rack_footprints(layout)))
    for i, (variant, support, x, z, yaw) in enumerate(struct.iter_unpack('<BHfff', stock)):
        if support != i:
            return False
        width, _, depth = sizes[variant]
        angle = math.radians(yaw)
        c, s = abs(math.cos(angle)), abs(math.sin(angle))
        # Half extents of the ground toy at 1.5x, projected onto the world axes.
        dx, dz = .75 * (c * width + s * depth), .75 * (s * width + c * depth)
        if not _available(obstacles, x - dx, z - dz, x + dx, z + dz):
            return False
    return True


def build_floor(data):
    source, result = BytesIO(data), BytesIO()

    def read(fmt):
        record = struct.Struct('<' + fmt)
        return record.unpack(source.read(record.size))

    def write(fmt, *values):
        result.write(struct.pack('<' + fmt, *values))

    magic, n_types, old_fixtures, count = read('4siii')
    if magic != b'CPS1' or n_types != 25 or not 6600 <= count <= 7000 or not 0 < old_fixtures <= 256:
        raise ValueError('Expected the 25-variant Floor 1 CPS1 file.')
    stock = data[-count * 15:]
    totals = Counter(stock[::15])
    racks = fixtures()
    write('4siii', magic, n_types, len(racks), count)
    needed = 0
    extra = []
    sizes = []
    for variant in range(n_types):
        length, = read('B')
        name = source.read(length)
        size = read('3f')
        sizes.append(size)
        write('B', length)
        result.write(name)
        write('3f', *size)
        for profile in range(3):
            _, old_capacity = read('HH')
            source.seek(old_capacity * 16, 1)
            if profile != TALL:
                write('HH', 0, 0)
                continue
            points = shelf_slots(size)
            if not points or not totals[variant]:
                raise ValueError(f'No stock or usable shelf for {name!r}.')
            quota = (totals[variant] + len(points) - 1) // len(points)
            needed += quota
            extra.extend([variant] * (quota * len(points) - totals[variant]))
            write('HH', quota, len(points))
            for point in points:
                write('4f', *point)
    old_anchors = source.read(13 * old_fixtures)
    if source.read() != stock or needed != len(racks):
        raise ValueError(f'Stock requires {needed} shelves, floor provides {len(racks)}.')
    anchors = b''.join(struct.pack('<Bfff', *pose) for pose in racks)
    result.write(anchors)
    result.write(stock)
    for i, variant in enumerate(extra, count):
        write('BHfff', variant, i, 0, 0, 0)
    stock_count = count + len(extra)
    if not 6600 <= stock_count <= 7000:
        raise ValueError(f'Shelf allocation would need {stock_count} toys.')
    result.seek(12)
    write('i', stock_count)
    layout = result.getvalue()
    if extra or (anchors != old_anchors and not stock_clears_fixtures(layout, stock, sizes)):
        from RebakeFloorPiles import rebuild
        return rebuild(layout)
    return layout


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
