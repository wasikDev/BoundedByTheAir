# -*- coding: utf-8 -*-
"""Wspólne narzędzia arkuszy warsztatowych PBM-3D (A3 poziomo, mm)."""
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Polygon, Rectangle, Circle, FancyBboxPatch, Ellipse, Arc
from matplotlib.lines import Line2D
import numpy as np

plt.rcParams["font.family"] = "DejaVu Sans"
plt.rcParams["hatch.linewidth"] = 0.4

W, H = 420.0, 297.0          # A3 mm
IN = 25.4
PAPER = "#fbfaf5"
INK = "#1d1d1b"
DIMC = "#2b4a7a"             # kolor wymiarów
CONF = {"A": "#2e7d32", "B": "#d08a00", "C": "#c62828"}

# Kolory materiałów (przybliżenia ekranowe)
COL = {
    "ig": "#6f7a4a",          # Interior Green ANA 611
    "ig_l": "#a9b18a",
    "blk": "#262626",         # czarny matowy (tablice)
    "metal": "#c5c9cd",       # goły metal (Alclad)
    "zc": "#c9b94a",          # chromian cynku żółty
    "glass": "#d6e8f0",
    "armor": "#6a6d70",
    "wood": "#c9a874",        # sklejka podłogi
    "lining": "#b7a98a",      # wyściółka dźwiękochłonna
    "cush": "#7b6a48",        # poduszka (khaki/OD)
    "hull": "#e9e7df",
    "cut": "#9aa0a6",         # przekrój konstrukcji
}

def sheet(code, title, sub, scale_txt, rev="1", date="2026-12-06"):
    fig = plt.figure(figsize=(W / IN, H / IN), dpi=100)
    fig.patch.set_facecolor(PAPER)
    bg = fig.add_axes([0, 0, 1, 1]); bg.set_xlim(0, W); bg.set_ylim(0, H); bg.axis("off")
    bg.set_zorder(-10)
    # ramka
    bg.add_patch(Rectangle((8, 8), W - 16, H - 16, fill=False, lw=1.4, ec=INK))
    bg.add_patch(Rectangle((10, 10), W - 20, H - 20, fill=False, lw=0.4, ec=INK))
    # tabliczka rysunkowa
    x0, y0, w, h = 250, 10, 160, 34
    bg.add_patch(Rectangle((x0, y0), w, h, fc="white", ec=INK, lw=1.0))
    for yy in (y0 + 12, y0 + 22):
        bg.add_line(Line2D([x0, x0 + w], [yy, yy], lw=0.5, c=INK))
    bg.add_line(Line2D([x0 + 118, x0 + 118], [y0, y0 + 22], lw=0.5, c=INK))
    bg.text(x0 + 3, y0 + 29.5, "PBM-3D MARINER — NASZA GRA  ·  Z1 / KOKPIT", fontsize=7.5, weight="bold", va="center")
    bg.text(x0 + 3, y0 + 25, "Dokumentacja warsztatowa wnętrza (plan do modelowania)", fontsize=5.6, va="center", color="#555")
    bg.text(x0 + 3, y0 + 17, title, fontsize=8.6, weight="bold", va="center")
    bg.text(x0 + 3, y0 + 5.5, sub, fontsize=5.6, va="center")
    bg.text(x0 + 121, y0 + 17, f"Arkusz {code}", fontsize=10, weight="bold", va="center")
    bg.text(x0 + 121, y0 + 8.5, f"Skala {scale_txt}\nWymiary w cm · rew. {rev}\n{date} · rys. Claude", fontsize=5.2, va="center", linespacing=1.3)
    # legenda pewności
    lx, ly = 12, 12
    bg.add_patch(Rectangle((lx, ly), 232, 9, fc="white", ec=INK, lw=0.5))
    bg.text(lx + 2, ly + 4.5, "Pewność:", fontsize=6, weight="bold", va="center")
    items = [("A", "źródło pierwotne (AN 01-35ED-1, rysunek z wymiarem)"),
             ("B", "z rysunku/zdjęcia w skali lub z logiki układu, ±10 cm"),
             ("C", "rekonstrukcja, do weryfikacji")]
    xx = lx + 15
    for k, t in items:
        bg.add_patch(Circle((xx + 2, ly + 4.5), 1.9, fc=CONF[k], ec="none"))
        bg.text(xx + 2, ly + 4.5, k, fontsize=5.5, color="white", weight="bold", ha="center", va="center")
        bg.text(xx + 5, ly + 4.5, t, fontsize=5.2, va="center")
        xx += 5 + len(t) * 1.02 + 6
    return fig, bg

def view(fig, x_mm, y_mm, xr, yr, scale, unit=1.0, title=None, bg=None):
    """Osie, w których 1 jednostka danych (m przy unit=1, cm przy unit=0.01) = 1000*unit/scale mm."""
    mm_per = 1000.0 * unit / scale
    w = (xr[1] - xr[0]) * mm_per; h = (yr[1] - yr[0]) * mm_per
    ax = fig.add_axes([x_mm / W, y_mm / H, w / W, h / H])
    ax.set_xlim(*xr); ax.set_ylim(*yr); ax.set_aspect("equal"); ax.axis("off")
    ax.patch.set_alpha(0)
    if title and bg is not None:
        bg.text(x_mm, y_mm + h + 3.2, title, fontsize=7.4, weight="bold", va="bottom")
    ax._mm = mm_per
    return ax

def poly(ax, pts, fc="none", ec=INK, lw=0.7, z=2, hatch=None, alpha=1.0, ls="-"):
    p = Polygon(pts, closed=True, fc=fc, ec=ec, lw=lw, zorder=z, hatch=hatch, alpha=alpha, ls=ls)
    ax.add_patch(p); return p

def rect(ax, x, y, w, h, fc="none", ec=INK, lw=0.7, z=2, hatch=None, alpha=1.0, ls="-", r=0):
    if r:
        p = FancyBboxPatch((x, y), w, h, boxstyle=f"round,pad=0,rounding_size={r}", fc=fc, ec=ec, lw=lw, zorder=z, hatch=hatch, alpha=alpha, ls=ls)
    else:
        p = Rectangle((x, y), w, h, fc=fc, ec=ec, lw=lw, zorder=z, hatch=hatch, alpha=alpha, ls=ls)
    ax.add_patch(p); return p

def line(ax, xs, ys, c=INK, lw=0.7, ls="-", z=3):
    ax.add_line(Line2D(xs, ys, c=c, lw=lw, ls=ls, zorder=z))

def circ(ax, x, y, r, fc="none", ec=INK, lw=0.7, z=3, ls="-"):
    p = Circle((x, y), r, fc=fc, ec=ec, lw=lw, zorder=z, ls=ls); ax.add_patch(p); return p

def _fmt(v):
    s = f"{v:.1f}".rstrip("0").rstrip(".")
    return s.replace(".", ",")

def dim(ax, p1, p2, off, txt=None, k=100.0, fs=5.0, c=DIMC):
    """Wymiar między p1 i p2, odsunięty o off mm prostopadle (znak = strona). k: mnożnik jednostek do cm."""
    mm = 1.0 / ax._mm
    p1 = np.array(p1, float); p2 = np.array(p2, float)
    d = p2 - p1; L = np.hypot(*d)
    if L == 0: return
    u = d / L; n = np.array([-u[1], u[0]]); s = np.sign(off) or 1
    a = p1 + n * off * mm; b = p2 + n * off * mm
    for p, q in ((p1, a), (p2, b)):
        line(ax, [p[0] + n[0] * s * 0.7 * mm, q[0] + n[0] * s * 1.2 * mm], [p[1] + n[1] * s * 0.7 * mm, q[1] + n[1] * s * 1.2 * mm], c=c, lw=0.28, z=6)
    ax.annotate("", xy=b, xytext=a, arrowprops=dict(arrowstyle="<|-|>", color=c, lw=0.4, shrinkA=0, shrinkB=0, mutation_scale=3.5), zorder=6)
    if txt is None:
        txt = _fmt(L * k)
    ang = np.degrees(np.arctan2(u[1], u[0]))
    if ang > 90.1 or ang < -89.9: ang -= 180
    m = (a + b) / 2
    ax.text(m[0], m[1], txt, fontsize=fs, color=c, ha="center", va="center", rotation=ang, zorder=7,
            bbox=dict(fc=PAPER, ec="none", pad=0.25))

def tag(ax, x, y, label, conf, tx, ty, fs=4.8, c=INK, rmm=2.2):
    """Odnośnik: punkt (x,y) -> kółko z numerem w (tx,ty) + kropka pewności."""
    r = rmm / ax._mm
    line(ax, [x, tx], [y, ty], c="#666", lw=0.3, z=8)
    circ(ax, x, y, r * 0.16, fc="#444", ec="none", z=8)
    circ(ax, tx, ty, r, fc="white", ec=c, lw=0.55, z=9)
    ax.text(tx, ty, label, fontsize=fs, ha="center", va="center", zorder=10, weight="bold")
    circ(ax, tx + r * 0.8, ty + r * 0.8, r * 0.4, fc=CONF[conf], ec="white", lw=0.3, z=11)

def note(bg, x, y, txt, fs=5.4, w=None, **kw):
    bg.text(x, y, txt, fontsize=fs, va="top", ha="left", linespacing=1.35, **kw)

def cbadge(bg, x, y, conf):
    bg.add_patch(Circle((x, y), 1.5, fc=CONF[conf], ec="none"))
    bg.text(x, y, conf, fontsize=4.6, color="white", weight="bold", ha="center", va="center")

def table(bg, x, y, cols, rows, widths, fs=5.0, rh=4.2, head_fc="#e8e6dc", conf_col=None):
    """Tabela na tle (mm). cols: nagłówki; rows: listy str; conf_col: indeks kolumny z A/B/C."""
    tw = sum(widths)
    bg.add_patch(Rectangle((x, y - rh), tw, rh, fc=head_fc, ec=INK, lw=0.4))
    xx = x
    for c, w_ in zip(cols, widths):
        bg.text(xx + 1, y - rh / 2, c, fontsize=fs, weight="bold", va="center")
        xx += w_
    yy = y - rh
    for i, r in enumerate(rows):
        nl = max(str(v).count("\n") + 1 for v in r)
        hh = rh * (0.75 + 0.62 * nl) if nl > 1 else rh
        bg.add_patch(Rectangle((x, yy - hh), tw, hh, fc="white" if i % 2 == 0 else "#f4f2ea", ec="#999", lw=0.25))
        xx = x
        for j, (v, w_) in enumerate(zip(r, widths)):
            if conf_col is not None and j == conf_col and v in CONF:
                cbadge(bg, xx + w_ / 2, yy - hh / 2, v)
            else:
                bg.text(xx + 1, yy - hh / 2, str(v), fontsize=fs, va="center", linespacing=1.15)
            xx += w_
        yy -= hh
    bg.add_patch(Rectangle((x, yy), tw, y - yy, fill=False, ec=INK, lw=0.5))
    return yy

def save(fig, path):
    fig.savefig(path, dpi=200, facecolor=PAPER)
    plt.close(fig)

def clipall(ax):
    for ch in ax.get_children():
        try:
            ch.set_clip_on(True); ch.set_clip_path(ax.patch)
        except Exception:
            pass
