#!/usr/bin/env python3
"""Compare one Unity playthrough with the measured market video at the same match counts."""
import argparse
import csv
from pathlib import Path
from statistics import median

from PIL import Image, ImageChops, ImageFilter


RESEARCH = Path(__file__).resolve().parents[1] / 'docs/research'
WIDTH, HEIGHT = 400, 392


def read_rows(path):
    with path.open(encoding='utf-8', newline='') as handle:
        return list(csv.DictReader(handle))


def measure(image, empty):
    difference = ImageChops.difference(image, empty)
    r, g, b = difference.split()
    mask = ImageChops.lighter(ImageChops.lighter(r, g), b).point(lambda level: 255 if level > 40 else 0)
    # Use the same opening / closing kernels and rectangular denominator as the source-video analysis.
    mask = mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
    mask = mask.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.MinFilter(5))
    filled = bytearray(mask.tobytes())
    largest, span = 0, 0
    for i in range(len(filled)):
        if not filled[i]:
            continue
        queue = [i]
        filled[i] = 0
        size, left, right = 0, WIDTH, -1
        while queue:
            index = queue.pop()
            y, x = divmod(index, WIDTH)
            size += 1
            left, right = min(x, left), max(x, right)
            for yy in range(max(0, y - 1), min(HEIGHT, y + 2)):
                for xx in range(max(0, x - 1), min(WIDTH, x + 2)):
                    pos = yy * WIDTH + xx
                    if filled[pos]:
                        filled[pos] = 0
                        queue.append(pos)
        if size > largest:
            largest, span = size, right - left + 1
    return largest * 100 / len(filled), span * 100 / WIDTH


def compare(directory):
    bounds = read_rows(directory / 'market-mouth.csv')[0]
    rect = tuple(round(float(bounds[key])) for key in ('left', 'top', 'right', 'bottom'))
    grades = read_rows(RESEARCH / 'goose-market-match-log.csv')
    frames = {int(row['组次']): round(int(row['帧号_首帧为0']) / 30) for row in grades}
    frames[0] = 7
    source = read_rows(RESEARCH / 'goose-market-footprint.csv')

    def capture(groups):
        with Image.open(directory / f'market-basket-{groups:03}.png') as image:
            return image.convert('RGB').crop(rect).resize((WIDTH, HEIGHT), Image.Resampling.BILINEAR)

    empty = capture(100)
    compare_picks(directory, grades)
    with (directory / 'market-reference-comparison.csv').open('w', encoding='utf-8', newline='') as handle:
        result = csv.writer(handle)
        result.writerow(('groups', 'video_second', 'reference_area_pct', 'rendered_area_pct', 'pickable_area_pct',
                         'reference_width_pct', 'rendered_width_pct', 'pickable_width_pct',
                         'rendered_area_delta_pp', 'rendered_width_delta_pp'))
        for row in read_rows(directory / 'market-progress.csv'):
            groups = int(row['groups'])
            nearby = [entry for entry in source if abs(int(entry['视频秒']) - frames[groups]) <= 2]
            actual_area, actual_width = measure(capture(groups), empty)
            ref_area = median(float(v['主体面积占比']) for v in nearby)
            ref_width = median(float(v['主体宽度占比']) for v in nearby)
            result.writerow((groups, frames[groups], round(ref_area, 2),
                             round(actual_area, 2), row['largest_area_pct'],
                             round(ref_width, 2), round(actual_width, 2), row['largest_width_pct'],
                             round(actual_area - ref_area, 2), round(actual_width - ref_width, 2)))


def compare_picks(directory, groups):
    reference = read_rows(RESEARCH / 'goose-market-items.csv')
    latest_frames = [int(groups[n - 1]['帧号_首帧为0']) for n in (25, 50, 75, 100)]
    measured = read_rows(directory / 'market-picks.csv')
    with (directory / 'market-phase-comparison.csv').open('w', encoding='utf-8', newline='') as handle:
        result = csv.writer(handle)
        result.writerow(('from_groups', 'to_groups', 'source_measured', 'source_large', 'source_center',
                         'unity_measured', 'unity_large', 'unity_center', 'unity_200ms_new_id', 'unity_500ms_new_id',
                         'unity_large_full_mesh', 'unity_sub_8pct_visible'))
        for index, end in enumerate((25, 50, 75, 100)):
            earliest = latest_frames[index - 1] if index > 0 else -1
            original = [v for v in reference if v['样帧号_首帧为0'] and
                        earliest < int(v['样帧号_首帧为0']) <= latest_frames[index] and v['可见轮廓宽_px']]
            current = [v for v in measured if end - 25 <= int(v['matched_groups_before']) < end]
            result.writerow((end - 25, end, len(original),
                             sum(float(v['宽高较大值占400px篮口百分比']) >= 25 for v in original),
                             sum(v['区域'] == '中中' for v in original), len(current),
                             sum(float(v['visible_long_side_pct']) >= 25 for v in current),
                             sum(1/3 <= float(v['mouth_x']) < 2/3 and 1/3 <= float(v['mouth_y']) < 2/3
                                 for v in current),
                             sum(int(v['revealed_ids_200ms']) > 0 for v in current),
                             sum(int(v['revealed_ids_500ms']) > 0 for v in current),
                             sum(float(v['mesh_long_side_pct']) >= 25 for v in current) if current and 'mesh_long_side_pct' in current[0] else '',
                             sum(float(v['visible_long_side_pct']) < 8 for v in current)))


def verify(directory, require_no_tools=False):
    # Project acceptance tolerances for a 3D round and one filmed reference, not publisher specifications.
    key_groups = {0, 25, 43, 50, 63, 75, 90, 94}
    comparison = {int(v['groups']): v for v in read_rows(directory / 'market-reference-comparison.csv')}
    failures = []
    picks = read_rows(directory / 'market-picks.csv')
    if len(picks) != 300 or {int(v['id']) for v in picks} != set(range(300)):
        failures.append('expected one row for each of the 300 originally dealt IDs')
    run = read_rows(directory / 'market-run.csv')
    if len(run) != 1:
        failures.append('expected a single completed measurement run')
    else:
        counts = run[0]
        if (int(counts['picked']), int(counts['triples']), int(counts['recoveries'])) != (300, 100, 0):
            failures.append('expected 300 pickups, 100 triples and zero forced recoveries')
        if require_no_tools and any(int(counts[field]) for field in ('reserve_transfers', 'collect_used', 'shuffle_used')):
            failures.append('the comparison run must finish without transferring items or using assists')
    for groups in sorted(key_groups):
        if groups not in comparison:
            failures.append(f'{groups} triples: missing measured capture')
            continue
        sample = comparison[groups]
        for field in ('rendered_area_delta_pp', 'rendered_width_delta_pp'):
            delta = float(sample[field])
            if abs(delta) > 10:
                failures.append(f'{groups} triples: {field} {delta:+.2f} pp exceeds 10 pp')
    phases = read_rows(directory / 'market-phase-comparison.csv')
    late = next(v for v in phases if v['from_groups'] == '75' and v['to_groups'] == '100')
    count = int(late['unity_measured'])
    if count == 0:
        failures.append('late phase: missing measured pickups')
    else:
        for field, minimum in [('unity_large', .25), ('unity_center', .70)]:
            share = int(late[field]) / count
            if share < minimum:
                failures.append(f'late phase: {field} {share:.1%} below {minimum:.0%}')
    cleared = comparison.get(100)
    if not cleared or float(cleared['rendered_area_pct']) != 0 or float(cleared['pickable_area_pct']) != 0:
        failures.append('cleared basket still has a rendered or selectable pile')
    if failures:
        raise SystemExit('Market reference checks failed\n' + '\n'.join(failures))
    print('Market reference checks passed: 8 match-count milestones, rendered area and width, late size and position, empty crate.')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('directory', type=Path, help='Directory with the market Play Mode captures')
    parser.add_argument('--verify', action='store_true', help='apply project acceptance tolerances')
    parser.add_argument('--verify-no-tools', action='store_true', help='also require all 100 triples without using assists')
    args = parser.parse_args()
    compare(args.directory)
    if args.verify or args.verify_no_tools:
        verify(args.directory, args.verify_no_tools)
