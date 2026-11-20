"""
MyApp Lottie FX 애니메이션 생성기.

  python tools/lottie/gen_fx.py            → MyApp/Assets/Lottie/Fx/*.json 생성

Lottie(JSON) 구조 공부용:
  comp(전체) → layers(층) → shapes(그룹) → [모양(el/rc/sh) + 칠(fl)/선(st) + 자르기(tm) + 변환(tr)]
  값은 고정 {"a":0,"k":값} 또는 키프레임 {"a":1,"k":[{"t":프레임,"s":[값]}, ...]}
캔버스 100x100, 60fps. 레이어 원점은 가운데(50,50) 기준으로 모양을 (0,0) 중심에 그린다.
"""
import json
import math
import os
import random

FR = 60
OUT = os.path.join(os.path.dirname(__file__), "..", "..", "MyApp", "Assets", "Lottie", "Fx")

# 팔레트 (테마와 상관없이 잘 보이는 색)
PURPLE = "#7C4DFF"
BLUE = "#2F80ED"
GREEN = "#12B76A"
RED = "#F04438"
AMBER = "#F79009"
PINK = "#EE46BC"
TEAL = "#15B79E"
SLATE = "#98A2B3"
TRACK = "#E4E7EC"
WHITE = "#FFFFFF"


# ── 값 / 키프레임 ─────────────────────────────────────────────

def rgb(hex_color):
    h = hex_color.lstrip("#")
    return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)] + [1]


def static(v):
    return {"a": 0, "k": v}


EASE = ({"x": [0.4], "y": [1]}, {"x": [0.6], "y": [0]})      # 부드럽게 (ease in-out)
OUTE = ({"x": [0.2], "y": [1]}, {"x": [0.3], "y": [0]})      # 튀어나오기 (ease out)
LINEAR = ({"x": [1], "y": [1]}, {"x": [0], "y": [0]})


def anim(keys, ease=EASE):
    """keys = [(프레임, 값), ...]. 값이 숫자면 [값] 으로."""
    out = []
    for i, (t, v) in enumerate(keys):
        k = {"t": t, "s": v if isinstance(v, list) else [v]}
        if i < len(keys) - 1:
            k["i"], k["o"] = ease
        out.append(k)
    return {"a": 1, "k": out}


def val(v):
    return v if isinstance(v, dict) else static(v)


# ── 모양 ─────────────────────────────────────────────────────

def ellipse(w, h=None, p=(0, 0)):
    return {"ty": "el", "p": val(list(p)), "s": val([w, h if h is not None else w]), "d": 1}


def rect(w, h, p=(0, 0), r=0):
    return {"ty": "rc", "p": val(list(p)), "s": val([w, h]), "r": val(r), "d": 1}


def path(verts, closed=False, ins=None, outs=None):
    n = len(verts)
    return {"ty": "sh", "ks": static({
        "i": ins or [[0, 0]] * n,
        "o": outs or [[0, 0]] * n,
        "v": [list(v) for v in verts],
        "c": closed,
    })}


def fill(color, o=100):
    c = color if isinstance(color, dict) else static(rgb(color))
    return {"ty": "fl", "c": c, "o": val(o), "r": 1}


def stroke(color, w, o=100):
    return {"ty": "st", "c": static(rgb(color)), "o": val(o), "w": val(w), "lc": 2, "lj": 2, "ml": 4}


def trim(s=0, e=100, o=0):
    return {"ty": "tm", "s": val(s), "e": val(e), "o": val(o), "m": 1}


def group(items, p=(0, 0), a=(0, 0), s=(100, 100), r=0, o=100):
    tr = {"ty": "tr", "p": val(list(p) if not isinstance(p, dict) else p), "a": val(list(a)),
          "s": val(list(s) if not isinstance(s, dict) else s), "r": val(r), "o": val(o),
          "sk": static(0), "sa": static(0)}
    return {"ty": "gr", "it": items + [tr]}


def layer(name, shapes, op, p=(50, 50), s=(100, 100), r=0, o=100):
    def v3(x, z):
        if isinstance(x, dict):
            for k in x["k"]:
                if len(k["s"]) == 2:
                    k["s"] = k["s"] + [z]
            return x
        return static(list(x) + [z])
    return {"ddd": 0, "ty": 4, "nm": name, "sr": 1,
            "ks": {"o": val(o), "r": val(r), "p": v3(p, 0), "a": static([0, 0, 0]), "s": v3(s, 100)},
            "ao": 0, "shapes": shapes, "ip": 0, "op": op, "st": 0, "bm": 0}


def comp(name, layers, op):
    for i, l in enumerate(layers):
        l["ind"] = i + 1
    return {"v": "5.7.4", "fr": FR, "ip": 0, "op": op, "w": 100, "h": 100, "nm": name,
            "ddd": 0, "assets": [], "layers": layers, "markers": []}


def pop(t0, peak=115, end=100, length=18):
    """0 → peak → end 로 튀어나오는 크기 키프레임"""
    return anim([(t0, [0, 0]), (t0 + length * 0.6, [peak, peak]), (t0 + length, [end, end])], OUTE)


def arc_points(cx, cy, r, a0, a1, n=24):
    """각도(도) a0 → a1 호를 점으로"""
    return [(cx + r * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
             cy + r * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def polygon_star(points, outer, inner, rot=-90):
    v = []
    for i in range(points * 2):
        r = outer if i % 2 == 0 else inner
        a = math.radians(rot + i * 180 / points)
        v.append((r * math.cos(a), r * math.sin(a)))
    return v


def heart_points(scale=1.4, n=64):
    v = []
    for i in range(n):
        t = 2 * math.pi * i / n
        x = 16 * math.sin(t) ** 3
        y = -(13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t))
        v.append((x * scale, y * scale + 2))
    return v


# ── 애니메이션들 ─────────────────────────────────────────────
# 각 함수 = (파일 이름, 이름, 분류, 쓰임) + comp

FX = []


def fx(key, name, category, hint):
    def deco(fn):
        FX.append((key, name, category, hint, fn))
        return fn
    return deco


# ===== 로딩 =====

@fx("spinner_arc", "스피너", "로딩", "불러오는 중 (작은 영역)")
def spinner_arc():
    op = 90
    track = group([ellipse(56), stroke(TRACK, 8)])
    arc = group([ellipse(56), trim(0, anim([(0, 8), (45, 78), (90, 8)]), anim([(0, 0), (90, 270)], LINEAR)), stroke(PURPLE, 8)])
    return comp("spinner_arc", [layer("arc", [arc], op, r=anim([(0, 0), (90, 720)], LINEAR)), layer("track", [track], op)], op)


@fx("dots_bounce", "점 튀기기", "로딩", "처리 중 (버튼 안 / 줄 안)")
def dots_bounce():
    op = 60
    colors = [PURPLE, BLUE, PINK]
    groups = []
    for i, x in enumerate((-24, 0, 24)):
        d = i * 8
        keys = [(0, [x, 0])] + ([(d, [x, 0])] if d else []) + [(d + 12, [x, -18]), (d + 24, [x, 0]), (op, [x, 0])]
        groups.append(group([ellipse(14), fill(colors[i])], p=anim(keys)))
    return comp("dots_bounce", [layer("dots", groups, op)], op)


@fx("bars_wave", "막대 물결", "로딩", "음성 / 데이터 수신 중")
def bars_wave():
    op = 60
    colors = [PURPLE, "#6E5BFF", BLUE, TEAL, GREEN]
    groups = []
    for i in range(5):
        x = -24 + i * 12
        d = i * 6
        keys = [(0, [100, 30])] + ([(d, [100, 30])] if d else []) + [(d + 15, [100, 100]), (d + 30, [100, 30]), (op, [100, 30])]
        groups.append(group([rect(8, 44, (0, -22), 4), fill(colors[i])], p=(x, 22), s=anim(keys)))
    return comp("bars_wave", [layer("bars", groups, op)], op)


@fx("pulse_ring", "퍼지는 링", "로딩", "연결 / 검색 / 위치 찾는 중")
def pulse_ring():
    op = 60
    dot = group([ellipse(22), fill(PURPLE)], s=anim([(0, [100, 100]), (30, [88, 88]), (60, [100, 100])]))
    ring1 = group([ellipse(30), stroke(PURPLE, 4)], s=anim([(0, [100, 100]), (60, [280, 280])]), o=anim([(0, 80), (60, 0)]))
    ring2 = group([ellipse(30), stroke(PURPLE, 4)],
                  s=anim([(0, [190, 190]), (29, [280, 280]), (30, [100, 100]), (60, [190, 190])], LINEAR),
                  o=anim([(0, 40), (29, 0), (30, 80), (60, 40)], LINEAR))
    return comp("pulse_ring", [layer("dot", [dot], op), layer("rings", [ring1, ring2], op)], op)


@fx("orbit_dots", "궤도", "로딩", "동기화 / 연결 대기")
def orbit_dots():
    op = 80
    orbit = group([ellipse(46), stroke(TRACK, 2)])
    dots = group([group([ellipse(12), fill(PURPLE)], p=(0, -23)), group([ellipse(9), fill(PINK)], p=(0, 23))],
                 r=anim([(0, 0), (op, 360)], LINEAR))
    core = group([ellipse(14), fill(BLUE)], s=anim([(0, [100, 100]), (40, [125, 125]), (80, [100, 100])]))
    return comp("orbit_dots", [layer("dots", [dots], op), layer("core", [core], op), layer("orbit", [orbit], op)], op)


@fx("progress_done", "진행 → 완료", "로딩", "업로드 / 저장 진행 후 완료")
def progress_done():
    op = 100
    track = group([ellipse(60), stroke(TRACK, 7)])
    arc = group([ellipse(60), trim(0, anim([(0, 0), (48, 100)], EASE)), stroke(GREEN, 7)], r=-90)
    check = group([path([(-13, 1), (-4, 10), (14, -9)]), trim(0, anim([(48, 0), (62, 100)], OUTE)), stroke(GREEN, 7)])
    # 마지막 장면이 "완료" 상태로 남도록 (한 번 재생하고 멈추는 용도)
    whole = [layer("check", [check], op), layer("arc", [arc], op), layer("track", [track], op)]
    return comp("progress_done", whole, op)


# ===== 피드백 =====

@fx("success_check", "성공", "피드백", "저장 / 등록 완료")
def success_check():
    op = 90
    burst = group([ellipse(64), stroke(GREEN, 3)], s=anim([(0, [100, 100]), (26, [150, 150])], OUTE), o=anim([(0, 0), (4, 70), (26, 0)]))
    circle = group([ellipse(64), fill(GREEN)], s=pop(0, 112))
    check = group([path([(-15, 1), (-4, 12), (17, -11)]), trim(0, anim([(12, 0), (30, 100)], OUTE)), stroke(WHITE, 7)])
    return comp("success_check", [layer("check", [check], op), layer("circle", [circle], op), layer("burst", [burst], op)], op)


@fx("error_cross", "실패", "피드백", "오류 / 실패 안내")
def error_cross():
    op = 90
    circle = group([ellipse(64), fill(RED)], s=pop(0, 112))
    l1 = group([path([(-12, -12), (12, 12)]), trim(0, anim([(12, 0), (22, 100)], OUTE)), stroke(WHITE, 7)])
    l2 = group([path([(12, -12), (-12, 12)]), trim(0, anim([(20, 0), (30, 100)], OUTE)), stroke(WHITE, 7)])
    shake = anim([(0, 0), (32, 0), (36, -10), (40, 9), (44, -6), (48, 3), (52, 0), (op, 0)])
    return comp("error_cross", [layer("x", [l1, l2], op, r=shake), layer("circle", [circle], op, r=shake)], op)


@fx("warning_alert", "경고", "피드백", "주의 / 확인 필요")
def warning_alert():
    op = 90
    tri_v = [(0, -27), (29, 23), (-29, 23)]
    tri = group([path(tri_v, True), fill(AMBER), stroke(AMBER, 8)], s=pop(0, 112))
    mark = group([group([rect(6, 18, (0, -3), 3), fill(WHITE)]), group([ellipse(7, 7, (0, 14)), fill(WHITE)])], s=pop(8, 120))
    wiggle = anim([(0, 0), (24, 0), (28, -8), (32, 7), (36, -5), (40, 3), (44, 0), (op, 0)])
    return comp("warning_alert", [layer("mark", [mark], op, p=(50, 54), r=wiggle), layer("tri", [tri], op, p=(50, 52), r=wiggle)], op)


@fx("info_bubble", "안내", "피드백", "도움말 / 정보")
def info_bubble():
    op = 90
    circle = group([ellipse(62), fill(BLUE)], s=pop(0, 110))
    dot = group([ellipse(8), fill(WHITE)], p=(0, -14), s=pop(10, 130))
    bar = group([rect(7, 22, (0, -11), 3.5), fill(WHITE)], p=(0, 18), s=anim([(14, [100, 0]), (28, [100, 100])], OUTE))
    return comp("info_bubble", [layer("i", [dot, bar], op), layer("circle", [circle], op, s=anim([(0, [100, 100]), (50, [100, 100]), (65, [106, 106]), (80, [100, 100])]))], op)


@fx("heart_like", "좋아요", "피드백", "좋아요 / 즐겨찾기 누를 때")
def heart_like():
    op = 90
    heart = group([path(heart_points(), True), fill(PINK)], s=anim([(0, [0, 0]), (12, [125, 125]), (20, [92, 92]), (26, [100, 100])], OUTE))
    sparks = []
    for i in range(8):
        a = math.radians(i * 45 - 90)
        x0, y0 = math.cos(a) * 26, math.sin(a) * 26
        x1, y1 = math.cos(a) * 42, math.sin(a) * 42
        c = [PINK, AMBER, PURPLE, BLUE][i % 4]
        sparks.append(group([ellipse(7), fill(c)], p=anim([(6, [x0, y0]), (26, [x1, y1])], OUTE),
                            s=anim([(6, [0, 0]), (12, [100, 100]), (26, [0, 0])])))
    return comp("heart_like", [layer("heart", [heart], op), layer("sparks", sparks, op)], op)


@fx("star_rating", "별점", "피드백", "평가 / 중요 표시")
def star_rating():
    op = 90
    star = group([path(polygon_star(5, 30, 13), True), fill(AMBER), stroke(AMBER, 5)],
                 s=anim([(0, [0, 0]), (14, [118, 118]), (22, [100, 100])], OUTE), r=anim([(0, -40), (22, 0)], OUTE))
    sparkles = []
    for i, (x, y) in enumerate([(-34, -24), (34, -20), (30, 30), (-30, 28)]):
        d = 10 + i * 3
        plus = group([path([(0, -6), (0, 6)]), path([(-6, 0), (6, 0)]), stroke(AMBER, 3)], p=(x, y),
                     s=anim([(d, [0, 0]), (d + 8, [120, 120]), (d + 22, [0, 0])]))
        sparkles.append(plus)
    return comp("star_rating", [layer("star", [star], op), layer("sparkles", sparkles, op)], op)


@fx("confetti", "축하", "피드백", "목표 달성 / 첫 등록")
def confetti():
    op = 90
    rnd = random.Random(7)
    colors = [PURPLE, PINK, AMBER, GREEN, BLUE, TEAL]
    pieces = []
    for i in range(18):
        a = math.radians(rnd.uniform(200, 340))
        dist = rnd.uniform(30, 46)
        px, py = math.cos(a) * dist, math.sin(a) * dist
        fall = py + rnd.uniform(40, 60)
        w, h = (rnd.choice([(6, 10), (8, 8), (5, 12)]))
        spin = rnd.choice([-1, 1]) * rnd.uniform(180, 540)
        shape = ellipse(w) if i % 3 == 0 else rect(w, h, (0, 0), 1.5)
        pieces.append(group([shape, fill(colors[i % len(colors)])],
                            p=anim([(0, [0, 10]), (18, [px, py]), (70, [px * 1.25, fall])], OUTE),
                            r=anim([(0, 0), (70, spin)], LINEAR),
                            o=anim([(0, 0), (3, 100), (55, 100), (70, 0)])))
    popper = group([path([(-10, 30), (10, 30), (0, 8)], True), fill(PURPLE), stroke(PURPLE, 4)],
                   s=anim([(0, [100, 100]), (6, [115, 85]), (14, [100, 100])], OUTE))
    return comp("confetti", [layer("pieces", pieces, op), layer("popper", [popper], op, p=(50, 56))], op)


# ===== 인터랙션 =====

@fx("bell_ring", "알림 종", "인터랙션", "새 알림 도착")
def bell_ring():
    op = 90
    body_v = [(-22, 14), (-17, 8), (-15, -8), (0, -23), (15, -8), (17, 8), (22, 14)]
    ins = [[0, 0], [0, 0], [-1, 7], [-9, 0], [-1, -8], [0, 0], [0, 0]]
    outs = [[0, 0], [0, 0], [1, -8], [9, 0], [1, 7], [0, 0], [0, 0]]
    body = group([path(body_v, True, ins, outs), fill(PURPLE), stroke(PURPLE, 4)])
    knob = group([ellipse(7, 7, (0, -26)), fill(PURPLE)])
    clapper = group([ellipse(10, 10, (0, 20)), fill(PURPLE)], r=anim([(0, 0), (6, -14), (12, 12), (18, -9), (24, 6), (30, 0), (op, 0)]))
    swing = anim([(0, 0), (6, 18), (12, -16), (18, 12), (24, -8), (30, 4), (36, 0), (op, 0)])
    badge = group([ellipse(16), fill(RED), stroke(WHITE, 3)], p=(17, -18), s=pop(8, 125))
    return comp("bell_ring", [layer("badge", [badge], op),
                              layer("bell", [group([body, knob], r=swing, p=(0, 0)), clapper], op)], op)


@fx("upload_cloud", "업로드", "인터랙션", "파일 올리는 중")
def upload_cloud():
    op = 60
    cloud = group([group([ellipse(26, 26, (-14, 4)), fill(BLUE)]), group([ellipse(34, 34, (2, -4)), fill(BLUE)]),
                   group([ellipse(24, 24, (18, 6)), fill(BLUE)]), group([rect(52, 16, (2, 12), 8), fill(BLUE)])])
    arrow = group([path([(0, 12), (0, -8)]), path([(-8, -1), (0, -9), (8, -1)]), stroke(WHITE, 5)],
                  p=anim([(0, [2, 14]), (40, [2, -2]), (60, [2, -2])], EASE), o=anim([(0, 0), (12, 100), (40, 100), (55, 0)]))
    return comp("upload_cloud", [layer("arrow", [arrow], op, p=(48, 54)), layer("cloud", [cloud], op, p=(48, 48))], op)


@fx("download_tray", "다운로드", "인터랙션", "내려받는 중 / 저장")
def download_tray():
    op = 60
    tray = group([path([(-24, 4), (-24, 18), (24, 18), (24, 4)]), stroke(TEAL, 6)])
    arrow = group([path([(0, -18), (0, 6)]), path([(-9, -3), (0, 6), (9, -3)]), stroke(TEAL, 6)],
                  p=anim([(0, [0, -14]), (36, [0, 0]), (60, [0, 0])], EASE), o=anim([(0, 0), (10, 100), (40, 100), (56, 0)]))
    return comp("download_tray", [layer("arrow", [arrow], op, p=(50, 48)), layer("tray", [tray], op, p=(50, 52))], op)


@fx("sync_rotate", "동기화", "인터랙션", "동기화 / 새로고침")
def sync_rotate():
    op = 80
    r = 22
    items = []
    for a0 in (200, 20):
        a1 = a0 + 130
        items.append(group([path(arc_points(0, 0, r, a0, a1)), stroke(GREEN, 6)]))
        tip = math.radians(a1)
        tx, ty = r * math.cos(tip), r * math.sin(tip)
        # 화살촉: 끝점에서 진행 방향 앞쪽으로 삼각형
        dx, dy = -math.sin(tip), math.cos(tip)
        nx, ny = math.cos(tip), math.sin(tip)
        head = [(tx + dx * 8, ty + dy * 8), (tx + nx * 7, ty + ny * 7), (tx - nx * 7, ty - ny * 7)]
        items.append(group([path(head, True), fill(GREEN), stroke(GREEN, 2)]))
    return comp("sync_rotate", [layer("arrows", [group(items, r=anim([(0, 0), (60, 360), (op, 360)], EASE))], op)], op)


@fx("search_scan", "검색", "인터랙션", "찾는 중 / 결과 없음")
def search_scan():
    op = 80
    glass = group([group([ellipse(30), stroke(PURPLE, 6)]), group([path([(11, 11), (24, 24)]), stroke(PURPLE, 7)]),
                   group([path(arc_points(0, 0, 8, 200, 260, 8)), stroke(WHITE, 3)], o=70)],
                  p=anim([(0, [-8, -8]), (20, [8, -8]), (40, [8, 8]), (60, [-8, 8]), (80, [-8, -8])], EASE))
    return comp("search_scan", [layer("glass", [glass], op, p=(48, 48))], op)


@fx("paper_plane", "보내기", "인터랙션", "메일 / 메시지 전송")
def paper_plane():
    op = 80
    plane = group([group([path([(-20, 2), (22, -16), (6, 18), (0, 6)], True), fill(BLUE), stroke(BLUE, 3)]),
                   group([path([(22, -16), (0, 6)]), stroke(WHITE, 2.5)])])
    move = anim([(0, [0, 0]), (14, [-4, 3]), (34, [56, -40]), (35, [-56, 40]), (56, [0, 0]), (op, [0, 0])], EASE)
    fade = anim([(0, 100), (26, 100), (34, 0), (35, 0), (44, 100), (op, 100)])
    trail = group([path([(-36, 12), (-22, 6)]), path([(-34, 22), (-18, 14)]), stroke(SLATE, 3)],
                  o=anim([(14, 0), (22, 80), (34, 0)]))
    return comp("paper_plane", [layer("plane", [group([plane], p=move)], op, o=fade), layer("trail", [trail], op)], op)


@fx("trash_delete", "삭제", "인터랙션", "삭제 / 비우기")
def trash_delete():
    op = 80
    can = group([group([rect(34, 38, (0, 8), 6), fill(RED)]),
                 group([path([(-7, -3), (-7, 18)]), path([(0, -3), (0, 18)]), path([(7, -3), (7, 18)]), stroke(WHITE, 3)])])
    lid = group([group([rect(42, 6, (0, 0), 3), fill(RED)]), group([rect(14, 6, (0, -5), 3), fill(RED)])],
                p=(20, -16), a=(20, 0), r=anim([(0, 0), (8, 0), (18, -28), (40, -28), (50, 0), (op, 0)], OUTE))
    paper = group([rect(14, 16, (0, 0), 2), fill(SLATE)], p=anim([(16, [0, -42]), (34, [0, 2]), (op, [0, 2])], EASE),
                  o=anim([(16, 0), (20, 100), (32, 100), (36, 0)]))
    return comp("trash_delete", [layer("lid", [lid], op), layer("can", [can], op), layer("paper", [paper], op)], op)


@fx("lock_unlock", "잠금 해제", "인터랙션", "로그인 / 권한 열림")
def lock_unlock():
    op = 90
    body = group([rect(40, 32, (0, 10), 8), fill(PURPLE)])
    hole = group([ellipse(8, 8, (0, 7)), fill(WHITE), ]), group([rect(4, 9, (0, 13), 2), fill(WHITE)])
    shackle = group([path(arc_points(0, -6, 12, 180, 360, 16) + [(12, 4)], False), path([(-12, -6), (-12, 4)]), stroke(PURPLE, 6)],
                    p=anim([(0, [0, 0]), (20, [0, 0]), (32, [0, -9]), (66, [0, -9]), (76, [0, 0]), (op, [0, 0])], OUTE),
                    r=anim([(0, 0), (32, 0), (40, -12), (60, -12), (68, 0), (op, 0)]))
    return comp("lock_unlock", [layer("body", [body, hole[0], hole[1]], op), layer("shackle", [shackle], op)], op)


@fx("toggle_switch", "스위치", "인터랙션", "켜기 / 끄기")
def toggle_switch():
    op = 90
    track_color = {"a": 1, "k": [
        {"t": 0, "s": rgb(SLATE), "i": EASE[0], "o": EASE[1]},
        {"t": 10, "s": rgb(SLATE), "i": EASE[0], "o": EASE[1]},
        {"t": 25, "s": rgb(GREEN), "i": EASE[0], "o": EASE[1]},
        {"t": 55, "s": rgb(GREEN), "i": EASE[0], "o": EASE[1]},
        {"t": 70, "s": rgb(SLATE)}]}
    track = group([rect(64, 36, (0, 0), 18), fill(track_color)])
    knob = group([ellipse(28), fill(WHITE)], p=anim([(0, [-14, 0]), (10, [-14, 0]), (25, [14, 0]), (55, [14, 0]), (70, [-14, 0]), (op, [-14, 0])], OUTE),
                 s=anim([(10, [100, 100]), (17, [115, 90]), (25, [100, 100]), (55, [100, 100]), (62, [115, 90]), (70, [100, 100])]))
    return comp("toggle_switch", [layer("knob", [knob], op), layer("track", [track], op)], op)


@fx("wifi_signal", "신호", "인터랙션", "네트워크 / 연결 상태")
def wifi_signal():
    op = 80
    dot = group([ellipse(9, 9, (0, 20)), fill(BLUE)])
    arcs = []
    for i, r in enumerate((12, 23, 34)):
        t0 = 6 + i * 8
        arcs.append(group([path(arc_points(0, 20, r, 225, 315, 16)), stroke(BLUE, 6)],
                          o=anim([(0, 15), (t0, 15), (t0 + 6, 100), (56, 100), (66, 15), (op, 15)])))
    return comp("wifi_signal", [layer("wifi", [dot] + arcs, op, p=(50, 46))], op)


@fx("battery_charge", "충전", "인터랙션", "충전 / 용량 / 진행")
def battery_charge():
    op = 90
    shell = group([rect(52, 28, (0, 0), 6), stroke(SLATE, 4)])
    tip = group([rect(5, 10, (29, 0), 2), fill(SLATE)])
    level = group([rect(44, 20, (22, 0), 3), fill(anim_color([(0, RED), (30, AMBER), (60, GREEN)]))],
                  p=(-22, 0), s=anim([(0, [5, 100]), (60, [100, 100]), (80, [100, 100]), (op, [5, 100])]))
    bolt = group([path([(3, -10), (-6, 2), (0, 2), (-3, 11), (7, -2), (1, -2)], True), fill(WHITE)],
                 o=anim([(0, 100), (45, 100), (52, 30), (60, 100)]))
    return comp("battery_charge", [layer("bolt", [bolt], op), layer("level", [level], op), layer("shell", [shell, tip], op)], op)


def anim_color(keys):
    k = []
    for i, (t, c) in enumerate(keys):
        e = {"t": t, "s": rgb(c)}
        if i < len(keys) - 1:
            e["i"], e["o"] = EASE
        k.append(e)
    return {"a": 1, "k": k}


@fx("chat_typing", "입력 중", "인터랙션", "상대가 입력 중")
def chat_typing():
    op = 60
    bubble = group([group([rect(64, 38, (0, 0), 19), fill(PURPLE)]), group([path([(-20, 14), (-28, 26), (-8, 17)], True), fill(PURPLE)])])
    dots = []
    for i, x in enumerate((-14, 0, 14)):
        d = i * 8
        keys = [(0, [x, 0])] + ([(d, [x, 0])] if d else []) + [(d + 10, [x, -6]), (d + 20, [x, 0]), (op, [x, 0])]
        dots.append(group([ellipse(8), fill(WHITE)], p=anim(keys)))
    return comp("chat_typing", [layer("dots", dots, op, p=(52, 46)), layer("bubble", [bubble], op, p=(52, 46))], op)


@fx("rocket_launch", "출발", "인터랙션", "시작 / 배포 / 업그레이드")
def rocket_launch():
    op = 90
    body = group([path([(0, -26), (10, -10), (10, 12), (-10, 12), (-10, -10)], True,
                       [[0, 0], [-1, -8], [0, 0], [0, 0], [0, 0]], [[0, 0], [0, 0], [0, 0], [0, 0], [1, -8]]), fill(PURPLE)])
    window = group([ellipse(9, 9, (0, -6)), fill(WHITE)])
    fins = group([group([path([(-10, 2), (-18, 14), (-10, 12)], True), fill(PINK)]), group([path([(10, 2), (18, 14), (10, 12)], True), fill(PINK)])])
    flame = group([path([(-6, 13), (0, 28), (6, 13)], True), fill(AMBER)], a=(0, 13), p=(0, 13),
                  s=anim([(t, [100, 70 + 40 * ((t // 4) % 2)]) for t in range(0, op + 1, 4)], LINEAR))
    rise = anim([(0, [50, 54]), (40, [50, 54]), (66, [50, -30]), (67, [50, 130]), (88, [50, 54]), (op, [50, 54])], EASE)
    shake = anim([(t, (3 if (t // 3) % 2 else -3) if 20 <= t <= 40 else 0) for t in range(0, op + 1, 3)], LINEAR)
    return comp("rocket_launch", [layer("rocket", [group([window, body, fins], r=shake), flame], op, p=rise)], op)


@fx("hourglass", "모래시계", "인터랙션", "대기 / 예약 / 시간")
def hourglass():
    op = 90
    frame = group([path([(-16, -24), (16, -24), (2, 0), (16, 24), (-16, 24), (-2, 0)], True), stroke(AMBER, 4)])
    top_sand = group([path([(-11, -18), (11, -18), (0, -4)], True), fill(AMBER)], a=(0, -4), p=(0, -4),
                     s=anim([(0, [100, 100]), (45, [10, 10]), (op, [10, 10])]))
    bottom_sand = group([path([(0, 8), (11, 19), (-11, 19)], True), fill(AMBER)], a=(0, 19), p=(0, 19),
                        s=anim([(0, [10, 10]), (45, [100, 100]), (op, [100, 100])]))
    return comp("hourglass", [layer("glass", [frame, top_sand, bottom_sand], op, r=anim([(0, 0), (50, 0), (66, 180), (op, 180)], OUTE))], op)


@fx("checklist", "체크리스트", "인터랙션", "할 일 완료 / 단계 진행")
def checklist():
    op = 100
    rows = []
    for i, y in enumerate((-20, 0, 20)):
        t0 = 10 + i * 14
        box = group([rect(14, 14, (-20, y), 4), stroke(GREEN, 3)])
        check = group([path([(-25, y), (-21, y + 4), (-14, y - 4)]), trim(0, anim([(t0, 0), (t0 + 10, 100)], OUTE)), stroke(GREEN, 3.5)])
        line = group([path([(-4, y), (26, y)]), stroke(SLATE, 4)], o=anim([(t0, 100), (t0 + 10, 40)]))
        rows += [line, check, box]
    return comp("checklist", [layer("rows", rows, op)], op)


def main():
    os.makedirs(OUT, exist_ok=True)
    for key, name, category, hint, fn in FX:
        data = fn()
        with open(os.path.join(OUT, key + ".json"), "w", encoding="utf-8") as f:
            json.dump(data, f, separators=(",", ":"))
    # LottieLibrary.cs 에 붙여 넣을 줄
    for key, name, category, hint, fn in FX:
        print(f'            new("{key}", "{name}", "{category}", "{hint}"),')
    print(f"\n{len(FX)} files → {os.path.abspath(OUT)}")


if __name__ == "__main__":
    main()
