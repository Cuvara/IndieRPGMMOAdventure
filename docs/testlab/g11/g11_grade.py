#!/usr/bin/env python3
"""Grade a testlab run of the G11 scenario against the expected values in EXPECTED.md.

    python3 g11_grade.py <testlab run dir>      one PASS/FAIL row per expected value; exit 1 on any FAIL
    python3 g11_grade.py --selftest             synthetic data: the good run is all PASS, and each row goes
                                                red on data that breaks exactly what that row measures

Python standard library only. The run directory is what `testlab.py run docs/testlab/g11/G11-gameobject-proof.json`
writes: client-0/ (A) and client-1/ (B) with events.ndjson, samples.ndjson and summary.json, and
server/entities.ndjson (the game server's /debug/entities at 5 Hz).

The numbers below are the numbers in EXPECTED.md; each one has its derivation there. Step and action times are
read from G11-gameobject-proof.json, so the plan and the grader cannot drift apart. Missing evidence is FAIL, never
a quiet pass: a row that cannot be measured is red and says why.
"""

from __future__ import annotations

import argparse
import copy
import json
import math
import sys
import tempfile
from pathlib import Path

HERE = Path(__file__).resolve().parent
SCENARIO_PATH = HERE / "G11-gameobject-proof.json"

# --- expected values (derivations: EXPECTED.md) -------------------------------------------------------------
PLAYER_SPEED = 5.0            # ServerDefaults.DefaultPlayerSpeed, units/s
AOI_RADIUS = 50.0             # ServerDefaults.AoiRadius
SEPARATION_LIMIT = 45.0       # AOI minus a 5 unit margin; the planned worst case is about 34
VISIBLE_FRACTION = 0.98       # share of observer sample rows that must contain the other player
MOVE_TOL = 1.0                # units, displacement of a 4 s walk (20 u): +-0.2 s of input edge and send interval
SPEED_TOL = 0.75              # units/s around 5.0: 20 Hz sampling and interpolation
REST_TOL = 0.5                # units, rendered vs authoritative position of a player at rest
JUMP_APEX = 1.53              # units: 60 Hz semi-implicit Euler of JumpSpeed 8, Gravity 20 -> 1.5333
JUMP_APEX_TOL = 0.15
JUMP_AIR = 0.78               # seconds with rendered z above AIR_Z: 47 ticks at 60 Hz = 0.783
JUMP_AIR_TOL = 0.25
AIR_Z = 0.10
GROUND_TOL = 0.10             # units: flat map_01, ground z = 0
JUMP_RECEIVED_APEX = 1.50     # received z peak: snapshot chord error at the apex is at most 0.03
JUMP_RECEIVED_TOL = 0.10
DAMAGE_AMOUNT = 23            # attack 10 + Fire Bolt power 15 - enemy defense 2
ENEMY_HP = 100                # GAMESERVER_ENEMY_HP in the scenario
HP_AFTER_MIN = 69             # 100 - 23 - two 4-point burn ticks
HP_AFTER_MAX = 77             # 100 - 23
MIN_HITS = 4                  # of 8 planned casts
HOLD_S = 30.0                 # constants.EntityHoldTTL / ServerOptions.HoldTtl on a map
REJOIN_LIMIT_S = HOLD_S - 5.0
DROP_TOL_S = 1.0
HELD_POSITION_TOL = 0.5
SERVER_PLAYERS_FRACTION = 0.98
GAP_LIMIT_S = 1.0
SEE_AGAIN_S = 2.0
MIN_WINDOW_ROWS = 5


class Missing(Exception):
    """The evidence a row needs is not in the run directory."""


# --- scenario timeline --------------------------------------------------------------------------------------

def load_timeline(path: Path = SCENARIO_PATH) -> dict:
    sc = json.loads(Path(path).read_text(encoding="utf-8"))
    a, b = sc["per_client"][0], sc["per_client"][1]

    def action(client, kind):
        found = [x for x in client.get("actions", []) if x["kind"] == kind]
        if not found:
            raise Missing(f"scenario has no '{kind}' action")
        return found[0]

    return {
        "duration": float(sc["duration_s"]),
        "b_move1": b["steps"][0], "b_move2": b["steps"][1], "a_move": a["steps"][0],
        "a_jump_t0": float(action(a, "jump")["t0"]), "b_jump_t0": float(action(b, "jump")["t0"]),
        "cast": action(a, "cast_nearest_enemy"), "drop_t0": float(action(a, "reconnect")["t0"]),
    }


# --- evidence loading ---------------------------------------------------------------------------------------

def read_ndjson(path: Path) -> list:
    out = []
    try:
        with open(path, encoding="utf-8") as fh:
            for line in fh:
                line = line.strip()
                if line:
                    try:
                        out.append(json.loads(line))
                    except ValueError:
                        continue
    except OSError:
        pass
    return out


def read_json(path: Path):
    try:
        return json.loads(Path(path).read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return None


class Client:
    def __init__(self, directory: Path):
        self.events = read_ndjson(directory / "events.ndjson")
        self.samples = read_ndjson(directory / "samples.ndjson")
        self.summary = read_json(directory / "summary.json") or {}
        ids = [e.get("user_id") for e in self.events if e.get("event") == "in_world" and e.get("user_id")]
        self.user_ids = sorted(set(ids))
        self.uid = ids[0] if ids else self.summary.get("user_id")

    def events_named(self, name: str) -> list:
        return [e for e in self.events if e.get("event") == name]


class Run:
    def __init__(self, run_dir: Path):
        run_dir = Path(run_dir)
        self.a = Client(run_dir / "client-0")
        self.b = Client(run_dir / "client-1")
        self.server = read_ndjson(run_dir / "server" / "entities.ndjson")


# --- measurement helpers ------------------------------------------------------------------------------------

def stamp(e: dict):
    st = e.get("st")
    return float(st) if st is not None else None


def track(samples: list, entity_id: str) -> list:
    """(st, entity row) for every sample row that holds `entity_id` as a remote entity (local flag 0)."""
    out = []
    for s in samples:
        st = stamp(s)
        if st is None:
            continue
        for e in s.get("ents", []):
            if e[0] == entity_id and e[2] == 0:
                out.append((st, e))
    return out


def window(points: list, lo: float, hi: float) -> list:
    return [(st, e) for st, e in points if lo <= st <= hi]


def mean_rendered_xy(points: list, lo: float, hi: float) -> tuple:
    pts = window(points, lo, hi)
    if len(pts) < MIN_WINDOW_ROWS:
        raise Missing(f"only {len(pts)} sample rows of the entity in [{lo:g}, {hi:g}] s")
    return sum(e[3] for _, e in pts) / len(pts), sum(e[4] for _, e in pts) / len(pts)


def slope_xy(points: list, lo: float, hi: float) -> float:
    pts = window(points, lo, hi)
    if len(pts) < MIN_WINDOW_ROWS:
        raise Missing(f"only {len(pts)} sample rows of the entity in [{lo:g}, {hi:g}] s")
    n = len(pts)
    mt = sum(st for st, _ in pts) / n
    den = sum((st - mt) ** 2 for st, _ in pts)
    if den == 0:
        raise Missing("no time spread in the window")
    sx = sum((st - mt) * e[3] for st, e in pts) / den
    sy = sum((st - mt) * e[4] for st, e in pts) / den
    return math.hypot(sx, sy)


def server_xy(server: list, entity_id: str, lo: float, hi: float) -> tuple:
    xs, ys = [], []
    for row in server:
        st = stamp(row)
        if st is None or not lo <= st <= hi:
            continue
        for e in row.get("ents", []):
            if e[0] == entity_id:
                xs.append(e[2])
                ys.append(e[3])
    if len(xs) < 2:
        raise Missing(f"only {len(xs)} server samples of the entity in [{lo:g}, {hi:g}] s")
    return sum(xs) / len(xs), sum(ys) / len(ys)


def rendered_z(e: dict):
    if len(e) < 9:
        raise Missing("sample row has no rz/z entries: the 9-entry row (contract item 4) is missing")
    return float(e[7]), float(e[8])


def airtime(points: list, lo: float, hi: float, threshold: float) -> tuple:
    """(peak rz, seconds rz stays above `threshold` around the peak, linearly interpolated)."""
    pts = window(points, lo, hi)
    if len(pts) < MIN_WINDOW_ROWS:
        raise Missing(f"only {len(pts)} sample rows of the entity in [{lo:g}, {hi:g}] s")
    zs = [rendered_z(e)[0] for _, e in pts]
    sts = [st for st, _ in pts]
    peak_i = max(range(len(zs)), key=lambda i: zs[i])
    if zs[peak_i] <= threshold:
        return zs[peak_i], 0.0
    left = peak_i
    while left > 0 and zs[left - 1] > threshold:
        left -= 1
    right = peak_i
    while right < len(zs) - 1 and zs[right + 1] > threshold:
        right += 1
    t_left = sts[left]
    if left > 0:
        t_left = sts[left - 1] + (sts[left] - sts[left - 1]) * (threshold - zs[left - 1]) / (zs[left] - zs[left - 1])
    t_right = sts[right]
    if right < len(zs) - 1:
        t_right = sts[right] + (sts[right + 1] - sts[right]) * (zs[right] - threshold) / (zs[right] - zs[right + 1])
    return zs[peak_i], t_right - t_left


def fraction_with(samples: list, lo: float, hi: float, has) -> tuple:
    rows = [s for s in samples if stamp(s) is not None and lo <= stamp(s) <= hi]
    if len(rows) < MIN_WINDOW_ROWS:
        raise Missing(f"only {len(rows)} sample rows in [{lo:g}, {hi:g}] s")
    good = sum(1 for s in rows if has(s))
    return good / len(rows), len(rows)


def is_damage(e: dict) -> bool:
    return e.get("event") == "game_event" and str(e.get("type", "")).lower() == "damage"


def reconnect_facts(run: Run) -> dict:
    a = run.a
    requested = next((e for e in a.events_named("reconnect_requested") if e.get("dropped") is True), None)
    reconnected = next((e for e in a.events_named("reconnected")
                        if requested is not None and stamp(e) is not None and stamp(e) >= stamp(requested)), None)
    pre = next((e for e in a.events_named("pre_drop_state") if e.get("trigger") == "reconnect_action"), None)
    rejoins = a.events_named("rejoin_state")
    if requested is None or reconnected is None or not rejoins:
        raise Missing("A has no reconnect_requested(dropped) / reconnected / rejoin_state event")
    gen0 = min(int(r.get("generation", 0)) for r in rejoins)
    after = next((r for r in rejoins if int(r.get("generation", 0)) > gen0), None)
    if after is None:
        raise Missing("A has no rejoin_state with a higher generation")
    return {"requested": requested, "reconnected": reconnected, "pre": pre, "rejoin": after, "gen0": gen0}


# --- the rows -----------------------------------------------------------------------------------------------

def build_rows(run: Run, tl: dict) -> list:
    """[(row id, description, expected text, callable returning (ok, measured text))]"""
    a, b = run.a, run.b
    end = tl["duration"] - 1.0
    bm1, am, bm2 = tl["b_move1"], tl["a_move"], tl["b_move2"]
    fx = None  # reconnect facts, computed lazily once

    def facts():
        nonlocal fx
        if fx is None:
            fx = reconnect_facts(run)
        return fx

    def rejoin_st():
        return stamp(facts()["reconnected"])

    def b_in_a():
        return track(a.samples, b.uid)

    def a_in_b():
        return track(b.samples, a.uid)

    rows = []

    def row(rid, text, expected, fn):
        rows.append((rid, text, expected, fn))

    # P1 -------------------------------------------------------------------------------------------------
    def p1():
        got = (a.summary.get("presentation"), b.summary.get("presentation"))
        return got == ("gameobject", "gameobject"), f"A={got[0]} B={got[1]}"
    row("P1", "both clients present through the GameObject path", "presentation == gameobject (both)", p1)

    # V0 -------------------------------------------------------------------------------------------------
    def v0():
        worst = 0.0
        seen = 0
        for r in run.server:
            st = stamp(r)
            if st is None or st < 1.0 or st > end:
                continue
            pa = next((e for e in r.get("ents", []) if e[0] == a.uid), None)
            pb = next((e for e in r.get("ents", []) if e[0] == b.uid), None)
            if pa and pb:
                seen += 1
                worst = max(worst, math.hypot(pa[2] - pb[2], pa[3] - pb[3]))
        if seen < 20:
            raise Missing(f"only {seen} server samples holding both players")
        return worst <= SEPARATION_LIMIT, f"max separation {worst:.1f} u over {seen} samples (AOI {AOI_RADIUS:g})"
    row("V0", "A and B stay inside each other's AOI", f"max separation <= {SEPARATION_LIMIT:g} u", v0)

    # V1, V2 ---------------------------------------------------------------------------------------------
    def vis(samples, other, skip_after_rejoin):
        lo = 1.0
        rows_ = [s for s in samples if stamp(s) is not None and lo <= stamp(s) <= end]
        if skip_after_rejoin:
            r0 = rejoin_st()
            rows_ = [s for s in rows_ if not r0 <= stamp(s) < r0 + SEE_AGAIN_S]
        if len(rows_) < 50:
            raise Missing(f"only {len(rows_)} sample rows")
        good = sum(1 for s in rows_ if any(e[0] == other and e[2] == 0 for e in s.get("ents", [])))
        return good / len(rows_) >= VISIBLE_FRACTION, f"{good}/{len(rows_)} rows = {good / len(rows_):.3f}"
    row("V1", "A sees B in its sample rows", f">= {VISIBLE_FRACTION:.2f} of rows", lambda: vis(a.samples, b.uid, True))
    row("V2", "B sees A in its sample rows (also during A's link drop)", f">= {VISIBLE_FRACTION:.2f} of rows",
        lambda: vis(b.samples, a.uid, False))

    # M1..M5 ---------------------------------------------------------------------------------------------
    def displacement(points, step, direction, before, after):
        x0, y0 = mean_rendered_xy(points, *before)
        x1, y1 = mean_rendered_xy(points, *after)
        want = (direction[0] * PLAYER_SPEED * (step["t1"] - step["t0"]),
                direction[1] * PLAYER_SPEED * (step["t1"] - step["t0"]))
        err = math.hypot((x1 - x0) - want[0], (y1 - y0) - want[1])
        return err <= MOVE_TOL, f"d=({x1 - x0:+.2f}, {y1 - y0:+.2f}) want ({want[0]:+.1f}, {want[1]:+.1f}) err {err:.2f}"

    b1_before, b1_after = (bm1["t0"] - 1.5, bm1["t0"] - 0.5), (bm1["t1"] + 1.5, bm1["t1"] + 2.5)
    a_before, a_after = (am["t0"] - 1.5, am["t0"] - 0.5), (am["t1"] + 1.5, am["t1"] + 2.5)
    row("M1", "A sees B walk +y for 4 s", f"displacement (0, +20) +- {MOVE_TOL:g} u",
        lambda: displacement(b_in_a(), bm1, (bm1["x"], bm1["y"]), b1_before, b1_after))

    def speed(points, step):
        got = slope_xy(points, step["t0"] + 1.0, step["t1"] - 1.0)
        return abs(got - PLAYER_SPEED) <= SPEED_TOL, f"{got:.2f} u/s"
    row("M2", "A sees B at walking speed", f"{PLAYER_SPEED:g} +- {SPEED_TOL:g} u/s", lambda: speed(b_in_a(), bm1))
    row("M3", "B sees A walk -x for 4 s", f"displacement (-20, 0) +- {MOVE_TOL:g} u",
        lambda: displacement(a_in_b(), am, (am["x"], am["y"]), a_before, a_after))
    row("M4", "B sees A at walking speed", f"{PLAYER_SPEED:g} +- {SPEED_TOL:g} u/s", lambda: speed(a_in_b(), am))

    def rest():
        worst = 0.0
        parts = []
        for points, uid, win in ((b_in_a(), b.uid, b1_after), (a_in_b(), a.uid, a_after)):
            rx, ry = mean_rendered_xy(points, *win)
            sx, sy = server_xy(run.server, uid, *win)
            d = math.hypot(rx - sx, ry - sy)
            worst = max(worst, d)
            parts.append(f"{d:.2f}")
        return worst <= REST_TOL, f"rendered vs server {parts[0]} (B in A) {parts[1]} (A in B)"
    row("M5", "rendered position matches the server at rest", f"<= {REST_TOL:g} u", rest)

    # J1p..J2r -------------------------------------------------------------------------------------------
    def jump_rows(tag, who, t0, points_fn):
        def peak():
            pk, _ = airtime(points_fn(), t0, t0 + 1.6, AIR_Z)
            return abs(pk - JUMP_APEX) <= JUMP_APEX_TOL, f"peak rz {pk:.3f}"
        row(f"{tag}p", f"{who} jump: peak rendered z", f"{JUMP_APEX:g} +- {JUMP_APEX_TOL:g} u", peak)

        def air():
            _, dur = airtime(points_fn(), t0, t0 + 1.6, AIR_Z)
            return abs(dur - JUMP_AIR) <= JUMP_AIR_TOL, f"{dur:.2f} s above z {AIR_Z:g}"
        row(f"{tag}t", f"{who} jump: time in the air", f"{JUMP_AIR:g} +- {JUMP_AIR_TOL:g} s", air)

        def ground():
            vals = []
            for lo, hi in ((t0 - 1.0, t0 - 0.2), (t0 + 2.0, t0 + 3.0)):
                pts = window(points_fn(), lo, hi)
                if len(pts) < MIN_WINDOW_ROWS:
                    raise Missing(f"only {len(pts)} rows in [{lo:g}, {hi:g}] s")
                vals.append(max(abs(rendered_z(e)[0]) for _, e in pts))
            return max(vals) <= GROUND_TOL, f"max |rz| before {vals[0]:.3f}, after {vals[1]:.3f}"
        row(f"{tag}g", f"{who} jump: on the ground before and after", f"|rz| <= {GROUND_TOL:g} u", ground)

        def received():
            pts = window(points_fn(), t0, t0 + 1.6)
            if len(pts) < MIN_WINDOW_ROWS:
                raise Missing(f"only {len(pts)} rows")
            pk = max(rendered_z(e)[1] for _, e in pts)
            return abs(pk - JUMP_RECEIVED_APEX) <= JUMP_RECEIVED_TOL, f"peak received z {pk:.3f}"
        row(f"{tag}r", f"{who} jump: peak received z", f"{JUMP_RECEIVED_APEX:g} +- {JUMP_RECEIVED_TOL:g} u", received)

    jump_rows("J1", "B sees A", tl["a_jump_t0"], a_in_b)
    jump_rows("J2", "A sees B", tl["b_jump_t0"], b_in_a)

    # F1..F5 ---------------------------------------------------------------------------------------------
    def a_hits(client):
        return [e for e in client.events if is_damage(e) and e.get("source") == a.uid]

    def first_hit():
        hits = a_hits(b)
        if not hits:
            raise Missing("B recorded no Damage game_event with source A")
        return min(hits, key=lambda e: (stamp(e) if stamp(e) is not None else 1e9))

    def f1():
        n = len(a_hits(b))
        return n >= 1, f"{n} Damage events with source A in B's events"
    row("F1", "B sees A's Damage game_event", ">= 1 event, source = A's user id", f1)

    def f2():
        h = first_hit()
        ok = h.get("amount") == DAMAGE_AMOUNT and str(h.get("target", "")).startswith("enemy-")
        return ok, f"amount {h.get('amount')} target {h.get('target')}"
    row("F2", "first Damage: amount and target", f"amount == {DAMAGE_AMOUNT} (+- 0), target enemy-*", f2)

    def f3():
        key = lambda e: (e.get("tick"), e.get("target"), e.get("amount"))
        mine, theirs = {key(e) for e in a_hits(a)}, {key(e) for e in a_hits(b)}
        if not mine:
            raise Missing("A recorded no Damage game_event with source A")
        missing = sorted(mine - theirs, key=str)
        return not missing, f"{len(mine)} events at A, {len(missing)} missing at B"
    row("F3", "A and B record the same hits (tick, target, amount)", "0 of A's events missing at B", f3)

    def f4():
        h = first_hit()
        target, st = h.get("target"), stamp(h)
        if st is None:
            raise Missing("the Damage event has no scenario time")

        def hp_in(lo, hi, pick):
            vals = [e[4] for r in run.server if stamp(r) is not None and lo <= stamp(r) <= hi
                    for e in r.get("ents", []) if e[0] == target]
            if not vals:
                raise Missing(f"no server sample of {target} in [{lo:g}, {hi:g}] s")
            return pick(vals)
        before = hp_in(st - 1.5, st - 0.6, max)
        after = hp_in(st - 0.1, st + 1.0, min)
        ok = before == ENEMY_HP and HP_AFTER_MIN <= after <= HP_AFTER_MAX
        return ok, f"{target} hp {before} -> {after}"
    row("F4", "server hp of the first target drops by one hit",
        f"{ENEMY_HP} -> {HP_AFTER_MAX} (>= {HP_AFTER_MIN})", f4)

    def f5():
        n = len(a_hits(b))
        return n >= MIN_HITS, f"{n} Damage events with source A at B"
    row("F5", "enough hits landed", f">= {MIN_HITS} (8 casts planned)", f5)

    # C1..C12 --------------------------------------------------------------------------------------------
    def c1():
        st = stamp(facts()["requested"])
        return abs(st - tl["drop_t0"]) <= DROP_TOL_S, f"reconnect_requested at {st:.2f} s"
    row("C1", "A's link drop fired on schedule", f"{tl['drop_t0']:g} +- {DROP_TOL_S:g} s, dropped=true", c1)

    def c2():
        dt = stamp(facts()["reconnected"]) - stamp(facts()["requested"])
        return 0.0 < dt <= REJOIN_LIMIT_S, f"reconnected {dt:.2f} s after the drop"
    row("C2", "A reconnected inside the hold", f"0 < dt <= {REJOIN_LIMIT_S:g} s (hold {HOLD_S:g} s)", c2)

    def c3():
        r = facts()["rejoin"]
        ok = r.get("user_id") == a.uid and a.user_ids == [a.uid]
        return ok, f"rejoin user {r.get('user_id')}; in_world user ids {a.user_ids}"
    row("C3", "A came back as the same user", "same user id, one id in A's in_world events", c3)

    def c4():
        f = facts()
        r = f["rejoin"]
        ok = (r.get("entity_id") == a.uid and r.get("present") is True
              and int(r.get("generation", -1)) == f["gen0"] + 1)
        return ok, f"entity {r.get('entity_id')} present={r.get('present')} generation {f['gen0']} -> {r.get('generation')}"
    row("C4", "A's own entity is present in the first rejoin snapshot", "entity_id = A, present, generation + 1", c4)

    def c5():
        f = facts()
        pre, r = f["pre"], f["rejoin"]
        if pre is None or pre.get("x") is None or r.get("x") is None:
            raise Missing("pre_drop_state or rejoin_state has no position")
        d = math.hypot(pre["x"] - r["x"], pre["y"] - r["y"])
        return d <= HELD_POSITION_TOL, f"moved {d:.2f} u across the hold"
    row("C5", "the held entity kept its position", f"<= {HELD_POSITION_TOL:g} u", c5)

    def c6():
        rows_ = [r for r in run.server if stamp(r) is not None and 2.0 <= stamp(r) <= end]
        if len(rows_) < 50:
            raise Missing(f"only {len(rows_)} server samples")
        good = 0
        for r in rows_:
            players = [e[0] for e in r.get("ents", []) if e[1] == "player"]
            if len(players) == 2 and set(players) == {a.uid, b.uid}:
                good += 1
        return good / len(rows_) >= SERVER_PLAYERS_FRACTION, f"{good}/{len(rows_)} samples hold exactly A and B"
    row("C6", "the server holds exactly two players, A continuously",
        f">= {SERVER_PLAYERS_FRACTION:.2f} of samples", c6)

    def c7():
        f = facts()
        t_drop, t_back = stamp(f["requested"]), stamp(f["reconnected"])

        def only_a(s):
            others = [e for e in s.get("ents", []) if e[1] == "player" and e[2] == 0]
            return len(others) == 1 and others[0][0] == a.uid
        pre, n1 = fraction_with(b.samples, t_drop - 4.0, t_drop - 0.5, only_a)
        post, n2 = fraction_with(b.samples, t_back + 2.0, t_back + 6.0, only_a)
        ok = pre >= VISIBLE_FRACTION and post >= VISIBLE_FRACTION
        return ok, f"before {pre:.3f} of {n1} rows, after {post:.3f} of {n2} rows"
    row("C7", "B sees exactly one A entity before and after the drop", f">= {VISIBLE_FRACTION:.2f} of rows each", c7)

    def c8():
        ids = sorted({e[0] for s in b.samples for e in s.get("ents", []) if e[1] == "player" and e[2] == 0})
        return ids == [a.uid], f"remote player ids in B's rows: {len(ids)}"
    row("C8", "B never sees a second A entity in the whole run", "remote player ids == {A}", c8)

    def c9():
        f = facts()
        t_drop, t_back = stamp(f["requested"]), stamp(f["reconnected"])
        seen = sorted(st for st, _ in window(a_in_b(), t_drop - 1.0, t_back + 2.0))
        if len(seen) < MIN_WINDOW_ROWS:
            raise Missing("B has too few rows of A around the drop")
        gap = max(seen[i + 1] - seen[i] for i in range(len(seen) - 1))
        gap = max(gap, seen[0] - (t_drop - 1.0), (t_back + 2.0) - seen[-1])
        return gap <= GAP_LIMIT_S, f"longest absence of A in B's rows {gap:.2f} s"
    row("C9", "B keeps seeing A while A's entity is held", f"<= {GAP_LIMIT_S:g} s", c9)

    def c10():
        t_back = rejoin_st()
        first = next((st for st, _ in b_in_a() if st >= t_back), None)
        if first is None:
            return False, "A never sees B again after the rejoin"
        return first - t_back <= SEE_AGAIN_S, f"first row with B {first - t_back:.2f} s after the rejoin"
    row("C10", "A sees B again after the rejoin", f"<= {SEE_AGAIN_S:g} s", c10)

    c_before, c_after = (bm2["t0"] - 1.5, bm2["t0"] - 0.5), (bm2["t1"] + 1.5, bm2["t1"] + 2.5)
    row("C11", "A sees B walk -y for 3 s after the rejoin", f"displacement (0, -15) +- {MOVE_TOL:g} u",
        lambda: displacement(b_in_a(), bm2, (bm2["x"], bm2["y"]), c_before, c_after))

    def c12():
        rx, ry = mean_rendered_xy(b_in_a(), *c_after)
        sx, sy = server_xy(run.server, b.uid, *c_after)
        d = math.hypot(rx - sx, ry - sy)
        return d <= REST_TOL, f"rendered vs server {d:.2f} u"
    row("C12", "after the rejoin A's view of B matches the server", f"<= {REST_TOL:g} u", c12)

    return rows


def grade(run: Run, tl: dict) -> list:
    """[(id, status, text, expected, measured)] in row order."""
    out = []
    for rid, text, expected, fn in build_rows(run, tl):
        try:
            ok, measured = fn()
            status = "PASS" if ok else "FAIL"
        except Missing as exc:
            status, measured = "FAIL", f"no evidence: {exc}"
        except Exception as exc:  # a malformed run is red, never a crash that hides the other rows
            status, measured = "FAIL", f"error: {type(exc).__name__}: {exc}"
        out.append((rid, status, text, expected, measured))
    return out


def print_rows(rows: list) -> None:
    for rid, status, text, expected, measured in rows:
        print(f"{status:4}  {rid:4}  {text} | expected {expected} | measured {measured}")
    failed = [r[0] for r in rows if r[1] != "PASS"]
    print(f"{len(rows) - len(failed)}/{len(rows)} PASS" + (f"; FAIL: {', '.join(failed)}" if failed else ""))


# --- selftest -----------------------------------------------------------------------------------------------

SELFTEST_FLAWS = {
    "P1": "dots_presentation", "V0": "far_apart", "V1": "a_misses_b", "V2": "b_misses_a",
    "M1": "short_move", "M2": "slow_move", "M3": "short_a_move", "M4": "slow_a_move", "M5": "render_offset",
    "J1p": "low_jump", "J1t": "short_air", "J1g": "no_ground", "J1r": "no_received_z",
    "J2p": "low_jump_b", "J2t": "short_air_b", "J2g": "no_ground_b", "J2r": "no_received_z_b",
    "F1": "no_damage_event", "F2": "wrong_amount", "F3": "b_misses_hits", "F4": "no_hp_drop", "F5": "few_hits",
    "C1": "late_drop", "C2": "slow_rejoin", "C3": "other_user", "C4": "entity_missing", "C5": "moved_in_hold",
    "C6": "duplicate_player", "C7": "double_a", "C8": "ghost_a", "C9": "a_vanishes", "C10": "b_never_back",
    "C11": "no_move_after", "C12": "stale_b",
}


def synth(flaw: str | None, tl: dict) -> dict:
    """A synthetic run (parsed structures) that satisfies every row; `flaw` breaks what one row measures."""
    A, B = "uid-a", "uid-b"
    dur, hz = tl["duration"], 20.0
    bm1, am, bm2 = tl["b_move1"], tl["a_move"], tl["b_move2"]
    drop_t, back_t = tl["drop_t0"], tl["drop_t0"] + 4.0
    cast = tl["cast"]

    def prog(t, step, scale=1.0, stretch=1.0):
        # Distance walked by time t; `scale` shortens the walk, `stretch` slows it down over a longer time.
        span = (step["t1"] - step["t0"]) * stretch
        return PLAYER_SPEED * scale / stretch * min(max(t - step["t0"], 0.0), span)

    def pos(who, t, bad=False):
        if who == "A":
            k = 0.5 if flaw == "short_a_move" and not bad else 1.0
            st = 2.0 if flaw == "slow_a_move" else 1.0
            return 1.0 + am["x"] * prog(t, am, k, st), 0.5
        k = 0.5 if flaw == "short_move" else 1.0
        st = 2.0 if flaw == "slow_move" else 1.0
        y = 1.0 + bm1["y"] * prog(t, bm1, k, st) + bm2["y"] * prog(t, bm2, 1.0)
        if flaw == "no_move_after":
            y = 1.0 + bm1["y"] * prog(t, bm1)
        return -1.0, y

    def jump_z(t, t0, low=False, short=False, no_ground=False):
        tau = t - t0
        air = 0.4 if short else 0.78
        if 0.0 <= tau <= air:
            peak = 0.9 if low else 1.5333
            return peak * (1.0 - ((tau - air / 2.0) / (air / 2.0)) ** 2)
        if no_ground and (t0 + 2.0 <= t <= t0 + 3.0 or t0 - 1.0 <= t <= t0 - 0.2):
            return 0.4
        return 0.0

    def zs(who, t):
        if who == "A":
            low, short, ng = flaw == "low_jump", flaw == "short_air", flaw == "no_ground"
            t0 = tl["a_jump_t0"]
        else:
            low, short, ng = flaw == "low_jump_b", flaw == "short_air_b", flaw == "no_ground_b"
            t0 = tl["b_jump_t0"]
        rz = jump_z(t - 0.12, t0, low, short, ng)
        z = jump_z(t - 0.05, t0, low, short, False)
        if (who == "A" and flaw == "no_received_z") or (who == "B" and flaw == "no_received_z_b"):
            z = 0.0
        return rz, z

    def view_row(obs, t, other_present):
        own = "A" if obs == "A" else "B"
        oth = "B" if obs == "A" else "A"
        ents = []
        px, py = pos(own, t - 0.05)
        ents.append([A if own == "A" else B, "player", 1, px, py, px, py, 0.0, 0.0])
        if other_present:
            rx, ry = pos(oth, t - 0.12)
            rx2, ry2 = pos(oth, t - 0.05)
            if flaw == "render_offset":
                rx += 1.5
            if flaw == "stale_b" and obs == "A" and t >= bm2["t1"] + 1.0:
                ry = pos("B", bm2["t0"] - 1.0)[1]
            rz, z = zs(oth, t)
            ents.append([B if oth == "B" else A, "player", 0, rx, ry, rx2, ry2, rz, z])
        ents.append(["enemy-1", "mob", 0, 3.0, 3.0, 3.0, 3.0, 0.0, 0.0])
        return ents

    # sample rows
    a_samples, b_samples = [], []
    n = int(dur * hz)
    for i in range(n):
        t = i / hz
        in_gap = drop_t <= t < back_t
        # A's rows: none during its own drop; B is missing for the first 0.3 s after the rejoin (keyframe lag).
        if not in_gap:
            present = not (back_t <= t < back_t + 0.3)
            if flaw == "b_never_back" and t >= back_t:
                present = False
            if flaw == "a_misses_b" and i % 5 < 2:
                present = False
            a_samples.append({"st": t, "ents": view_row("A", t, present)})
        present_a = True
        if flaw == "b_misses_a" and i % 5 < 2:
            present_a = False
        if flaw == "a_vanishes" and drop_t <= t < back_t:
            present_a = False
        row_b = view_row("B", t, present_a)
        if flaw == "double_a" and drop_t - 3.0 <= t <= drop_t - 1.0:
            row_b.append(["uid-a2", "player", 0, 2.0, 2.0, 2.0, 2.0, 0.0, 0.0])
        if flaw == "ghost_a" and t >= back_t + 3.0:
            row_b.append(["uid-a-old", "player", 0, 2.0, 2.0, 2.0, 2.0, 0.0, 0.0])
        b_samples.append({"st": t, "ents": row_b})

    # server rows, 5 Hz
    first_hit = cast["t0"] + 0.6
    server = []
    for i in range(int(dur * 5)):
        t = i / 5.0
        ax, ay = pos("A", t)
        bx, by = pos("B", t)
        if flaw == "far_apart":
            bx += 40.0
        hp = ENEMY_HP
        if flaw != "no_hp_drop":
            if t >= first_hit + 0.2:
                hp = ENEMY_HP - DAMAGE_AMOUNT
            if t >= first_hit + 1.2:
                hp -= 4
        ents = [[A, "player", ax, ay, 100, 100, 0, 5.0], [B, "player", bx, by, 100, 100, 0, 5.0],
                ["enemy-1", "mob", 3.0, 3.0, hp, ENEMY_HP, 0, 2.5]]
        if flaw == "duplicate_player" and t > 10:
            ents.append(["uid-a2", "player", 0.0, 0.0, 100, 100, 0, 5.0])
        server.append({"st": t, "ents": ents})

    # events
    def game_events(amount_ok=True, hits=8, observer_misses=False):
        out = []
        for k in range(hits):
            amount = DAMAGE_AMOUNT if (amount_ok or k > 0) else DAMAGE_AMOUNT + 5
            out.append({"st": first_hit + k * 1.0, "event": "game_event", "tick": 1000 + k * 60, "type": "Damage",
                        "source": A, "target": "enemy-1" if k == 0 else f"enemy-{k + 1}", "amount": amount})
            out.append({"st": first_hit + k * 1.0, "event": "game_event", "tick": 1000 + k * 60, "type": "ProjectileHit",
                        "source": A, "target": "enemy-1", "amount": 0})
        return out

    hits = 3 if flaw == "few_hits" else 8
    a_events = [{"st": -1.0, "event": "in_world", "user_id": A},
                {"st": -0.9, "event": "rejoin_state", "user_id": A, "entity_id": A, "present": True, "keyframe": True,
                 "tick": 10, "x": 1.0, "y": 0.5, "hp": 100, "generation": 0}]
    a_events += game_events(hits=hits)
    drop_st = drop_t + (1.5 if flaw == "late_drop" else 0.02)
    back_st = drop_st + (28.0 if flaw == "slow_rejoin" else 4.0)
    a_events += [{"st": drop_st, "event": "pre_drop_state", "user_id": A, "entity_id": A, "tick": 2000,
                  "x": 1.0 - 20.0, "y": 0.5, "hp": 100, "trigger": "reconnect_action"},
                 {"st": drop_st, "event": "reconnect_requested", "dropped": True, "tap": "installed"},
                 {"st": back_st, "event": "reconnected", "generation": 1},
                 {"st": back_st + 0.1, "event": "rejoin_state",
                  "user_id": "uid-x" if flaw == "other_user" else A,
                  "entity_id": "uid-x" if flaw == "entity_missing" else A,
                  "present": flaw != "entity_missing", "keyframe": True, "tick": 2300,
                  "x": (1.0 - 20.0) + (3.0 if flaw == "moved_in_hold" else 0.0), "y": 0.5, "hp": 100, "generation": 1}]
    if flaw == "other_user":
        a_events.append({"st": back_st, "event": "in_world", "user_id": "uid-x"})
    b_events = [{"st": -1.0, "event": "in_world", "user_id": B}]
    if flaw == "no_damage_event":
        a_events = [e for e in a_events if e.get("event") != "game_event"]
        b_events += []
    elif flaw == "b_misses_hits":
        b_events += game_events(hits=hits)[:4]
    else:
        gevs = game_events(hits=hits)
        if flaw == "wrong_amount":
            gevs = game_events(amount_ok=False, hits=hits)
            a_events = [e for e in a_events if e.get("event") != "game_event"] + gevs
        b_events += gevs

    return {
        "a": {"events": a_events, "samples": a_samples,
              "summary": {"presentation": "dots" if flaw == "dots_presentation" else "gameobject", "user_id": A,
                          "outcome": "completed"}},
        "b": {"events": b_events, "samples": b_samples,
              "summary": {"presentation": "gameobject", "user_id": B, "outcome": "completed"}},
        "server": server,
    }


def write_run(data: dict, root: Path) -> Path:
    for key, name in (("a", "client-0"), ("b", "client-1")):
        d = root / name
        d.mkdir(parents=True, exist_ok=True)
        with open(d / "events.ndjson", "w", encoding="utf-8") as fh:
            for e in data[key]["events"]:
                fh.write(json.dumps(e) + "\n")
        with open(d / "samples.ndjson", "w", encoding="utf-8") as fh:
            for s in data[key]["samples"]:
                fh.write(json.dumps(s) + "\n")
        (d / "summary.json").write_text(json.dumps(data[key]["summary"]), encoding="utf-8")
    (root / "server").mkdir(parents=True, exist_ok=True)
    with open(root / "server" / "entities.ndjson", "w", encoding="utf-8") as fh:
        for r in data["server"]:
            fh.write(json.dumps(r) + "\n")
    return root


def selftest() -> int:
    tl = load_timeline()
    problems = []
    ids = [r[0] for r in build_rows(Run(Path(tempfile.gettempdir()) / "g11-none"), tl)]
    if set(ids) != set(SELFTEST_FLAWS):
        problems.append(f"flaw table and rows differ: {sorted(set(ids) ^ set(SELFTEST_FLAWS))}")

    with tempfile.TemporaryDirectory() as tmp:
        good = grade(Run(write_run(synth(None, tl), Path(tmp) / "good")), tl)
        print("good synthetic run:")
        print_rows(good)
        for rid, status, _, _, measured in good:
            if status != "PASS":
                problems.append(f"good run: row {rid} is {status} ({measured})")

        print("\nbad synthetic runs (each row must go FAIL on the data that breaks it):")
        for rid in ids:
            flaw = SELFTEST_FLAWS.get(rid)
            if flaw is None:
                continue
            bad = grade(Run(write_run(synth(flaw, tl), Path(tmp) / f"bad-{rid}")), tl)
            got = next(r for r in bad if r[0] == rid)
            others = sorted(r[0] for r in bad if r[1] == "FAIL" and r[0] != rid)
            print(f"  {rid:4} flaw {flaw:18} -> {got[1]}  ({got[4]})" + (f"  also red: {', '.join(others)}" if others else ""))
            if got[1] != "FAIL":
                problems.append(f"row {rid} stayed {got[1]} on flaw '{flaw}'")

        empty = grade(Run(Path(tmp) / "no-such-run"), tl)
        if any(r[1] == "PASS" for r in empty):
            problems.append("a run with no evidence passed a row: " + ", ".join(r[0] for r in empty if r[1] == "PASS"))
        else:
            print(f"\nempty run: all {len(empty)} rows FAIL (no evidence is never a pass)")

    if problems:
        print("\nSELFTEST FAILED")
        for p in problems:
            print("  " + p)
        return 1
    print("\nSELFTEST OK")
    return 0


def main(argv=None) -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("run_dir", nargs="?", help="a testlab run directory")
    ap.add_argument("--selftest", action="store_true", help="grade synthetic runs and prove every row can go red")
    ap.add_argument("--scenario", default=str(SCENARIO_PATH), help="scenario file to read step and action times from")
    ap.add_argument("--json", action="store_true", help="print the rows as JSON instead of text")
    args = ap.parse_args(argv)
    if args.selftest:
        return selftest()
    if not args.run_dir:
        ap.error("a run directory is required (or --selftest)")
    tl = load_timeline(Path(args.scenario))
    rows = grade(Run(Path(args.run_dir)), tl)
    if args.json:
        print(json.dumps([{"id": r[0], "status": r[1], "what": r[2], "expected": r[3], "measured": r[4]}
                          for r in rows], indent=2))
    else:
        print_rows(rows)
    return 0 if all(r[1] == "PASS" for r in rows) else 1


if __name__ == "__main__":
    sys.exit(main())
