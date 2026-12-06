"""Przekroje kadłuba i nowa siatka z przekrojów (sam numpy, bez bpy — używa m05_27_kadlub.py).

Układ jak w modelu: x w prawo, y = −s (s od nosa), z = h nad stępką.
Kadłub jest symetryczny: liczymy prawą połowę (x ≥ 0) od stępki do grzbietu i odbijamy.
"""
import numpy as np


class Bryla:
    def __init__(self, V, F, ostre):
        self.V = np.asarray(V, float)
        self.F = np.asarray(F, int)
        self.Fs = -self.V[self.F][:, :, 1]                # s wierzchołków trójkątów
        self.smin = self.Fs.min(1)
        self.smax = self.Fs.max(1)
        self.ostre = np.asarray(ostre, int).reshape(-1, 2)

    # ---------------------------------------------------------------- przekrój
    def przekroj(self, s):
        """Zamknięte pętle przekroju płaszczyzną s = const (lista tablic N×2: x, h)."""
        V = self.V
        d = -V[:, 1] - s
        d = np.where(np.abs(d) < 1e-7, 1e-7, d)
        m = (self.smin <= s) & (self.smax >= s)
        F = self.F[m]
        dF = d[F]
        segs = []
        for tri, dd in zip(F, dF):
            pk = []
            for i, j in ((0, 1), (1, 2), (2, 0)):
                if (dd[i] < 0) != (dd[j] < 0):
                    a, b = tri[i], tri[j]
                    pk.append((min(a, b), max(a, b)))
            if len(pk) == 2:
                segs.append(pk)
        if not segs:
            return []
        sasiad = {}
        for a, b in segs:
            sasiad.setdefault(a, []).append(b)
            sasiad.setdefault(b, []).append(a)
        punkt = {}

        def pkt(k):
            if k not in punkt:
                i, j = k
                t = d[i] / (d[i] - d[j])
                p = V[i] + t * (V[j] - V[i])
                punkt[k] = (p[0], p[2])
            return punkt[k]

        uzyte = set()
        kawalki = []

        def idz(start, prev):
            out = []
            cur = start
            while True:
                nast = [n for n in sasiad[cur] if n != prev and n not in uzyte]
                if not nast:
                    return out
                prev, cur = cur, nast[0]
                uzyte.add(cur)
                out.append(cur)

        for start in sasiad:
            if start in uzyte:
                continue
            uzyte.add(start)
            przod = idz(start, None)
            tyl = idz(start, przod[0] if przod else None)
            kawalki.append(tyl[::-1] + [start] + przod)
        kaw = [np.array([pkt(k) for k in kk]) for kk in kawalki]
        # zszyj kawałki, których końce leżą blisko (siatka z łatami bywa niedomknięta w przekroju)
        petle = []
        while kaw:
            cur = kaw.pop(0)
            while True:
                if np.linalg.norm(cur[0] - cur[-1]) < 1e-6 or not kaw:
                    break
                best = None
                for j, k2 in enumerate(kaw):
                    for odw in (False, True):
                        k3 = k2[::-1] if odw else k2
                        dd = np.linalg.norm(cur[-1] - k3[0])
                        if best is None or dd < best[0]:
                            best = (dd, j, k3)
                if best[0] > 0.03:
                    break
                cur = np.vstack([cur, best[2]])
                kaw.pop(best[1])
            petle.append(cur)
        return petle

    def ostre_w(self, s):
        """Punkty (x, h), gdzie ostre krawędzie przecinają płaszczyznę s."""
        V = self.V
        a, b = V[self.ostre[:, 0]], V[self.ostre[:, 1]]
        sa, sb = -a[:, 1] - s, -b[:, 1] - s
        m = (sa * sb) < 0
        t = sa[m] / (sa[m] - sb[m])
        p = a[m] + t[:, None] * (b[m] - a[m])
        return p[:, [0, 2]]


def polowa(petla):
    """Z pętli przekroju wybiera prawą połowę: od stępki (najniższe przecięcie x = 0) do grzbietu (najwyższe)."""
    P = petla
    n = len(P)
    przec = []
    for i in range(n):
        a, b = P[i], P[(i + 1) % n]
        if (a[0] > 0) != (b[0] > 0):
            t = a[0] / (a[0] - b[0])
            przec.append((i, a[1] + t * (b[1] - a[1])))
    if len(przec) < 2:
        return None
    i_dol = min(przec, key=lambda q: q[1])
    i_gor = max(przec, key=lambda q: q[1])
    out = [(0.0, i_dol[1])]
    # idź od stępki w stronę, w której x > 0
    i = (i_dol[0] + 1) % n
    krok = 1
    if P[i][0] <= 0:
        i = i_dol[0]
        krok = -1
    while True:
        if P[i][0] <= 0:
            break
        out.append(tuple(P[i]))
        i = (i + krok) % n
        if len(out) > n + 2:
            return None
    out.append((0.0, i_gor[1]))
    return np.array(out)


def dlugosci(C):
    L = np.r_[0, np.cumsum(np.linalg.norm(np.diff(C, axis=0), axis=1))]
    return L


def probkuj(C, l0, l1, n):
    """n+1 punktów równo po długości łuku między l0 i l1."""
    L = dlugosci(C)
    t = np.linspace(l0, l1, n + 1)
    return np.c_[np.interp(t, L, C[:, 0]), np.interp(t, L, C[:, 1])]


def najblizszy_luk(C, p):
    """Długość łuku punktu konturu najbliższego p."""
    L = dlugosci(C)
    best, bl = 1e9, 0
    for i in range(len(C) - 1):
        a, b = C[i], C[i + 1]
        ab = b - a
        t = np.clip(np.dot(p - a, ab) / max(np.dot(ab, ab), 1e-12), 0, 1)
        q = a + t * ab
        dd = np.linalg.norm(q - p)
        if dd < best:
            best, bl = dd, L[i] + t * (L[i + 1] - L[i])
    return bl, best


def wygladz_1d(Y, sigma, stale=()):
    """Wygładzanie Gaussa wzdłuż osi 0 (sigma w próbkach); wiersze ze zbioru `stale` zostają."""
    n = len(Y)
    if sigma <= 0 or n < 3:
        return Y.copy()
    r = int(3 * sigma) + 1
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    out = np.empty_like(Y)
    for i in range(n):
        lo, hi = max(0, i - r), min(n, i + r + 1)
        w = k[lo - i + r:hi - i + r]
        out[i] = (w[:, None] * Y[lo:hi].reshape(hi - lo, -1)).sum(0).reshape(Y.shape[1:]) / w.sum() if Y.ndim > 1 else (w * Y[lo:hi]).sum() / w.sum()
    for i in stale:
        out[i] = Y[i]
    return out


def stacje_domyslne():
    """Stacje przekrojów: gęściej przy dziobie (wnęka wieżyczki), na redanach i przy końcu ogona."""
    s = []

    def zakres(a, b, k):
        n = max(1, int(round((b - a) / k)))
        s.extend(np.linspace(a, b, n + 1)[:-1])
    zakres(0.16, 1.40, 0.03)        # przed 0,16 m: zaokrąglony czubek (czapa eliptyczna)
    zakres(1.40, 9.90, 0.10)
    zakres(9.90, 10.15, 0.05)
    s.append(10.150)                # tuż przed redanem głównym
    zakres(10.185, 10.40, 0.05)     # tuż za nim
    zakres(10.40, 18.10, 0.10)
    zakres(18.10, 18.70, 0.02)      # redan tylny i przejście w ogon
    zakres(18.70, 23.70, 0.10)
    zakres(23.70, 24.11, 0.03)
    s.append(24.11)
    return np.array(s)


def zalep_wycięcie(C):
    """Wnęka wieżyczki dziobowej robi w przekroju wcięcie od góry: grzbiet niżej niż „rogi”.
    Zastępujemy je płaskim wierzchem na wysokości rogów (wnękę wycina potem kula)."""
    im = int(np.argmax(C[:, 1]))
    if C[im, 1] - C[-1, 1] < 0.03 or im == len(C) - 1:
        return C
    return np.vstack([C[:im + 1], [[0.0, C[im, 1]]]])


def dziob_w_rzucie(S, R, k_od, s_do=1.9):
    """Dziób w rzucie z góry bez schodka: stara bryła miała pod wnęką wieżyczki węższy „podbródek” wystający przed
    szerszy kadłub (pionowe żebro na burcie przy s ≈ 0,9). Dla każdej linii pierścieni od obłej w górę szerokość x(s)
    zastąpiona wypukłą obwiednią (tylko poszerza), więc dziób zwęża się do przodu płynnie."""
    R = R.copy()
    n = int(np.searchsorted(S, s_do))
    for k in range(k_od, R.shape[1]):
        pts = list(zip(S[:n + 1], R[:n + 1, k, 0]))
        lan = []
        for q in pts:
            while len(lan) >= 2:
                a, b = lan[-2], lan[-1]
                if (b[0] - a[0]) * (q[1] - a[1]) - (b[1] - a[1]) * (q[0] - a[0]) >= 0:
                    lan.pop()
                else:
                    break
            lan.append(q)
        L = np.array(lan)
        xn = np.interp(S[:n + 1], L[:, 0], L[:, 1])
        R[:n + 1, k, 0] = np.maximum(R[:n + 1, k, 0], xn)
    return R


def dziob_z_wzorca(S, R, s_wz=1.9, s_kon=2.4, sigma=0.22):
    """Dziób od nowa z jednego czystego przekroju-wzorca (stacja s_wz): każdy pierścień przed nim to wzorzec
    przeskalowany do gładkich krzywych szerokości W(s), stępki K(s) i wierzchu T(s), zmierzonych na starej bryle
    i wygładzonych. Stara bryła miała tu węższy „podbródek” ze schodkiem i guzami — kształt z przekrojów ich nie gubi.
    Między s_wz i s_kon przejście do przekrojów zmierzonych (bez schodka)."""
    R = R.copy()
    S = np.asarray(S)
    W = R[:, :, 0].max(1); K = R[:, 0, 1]; T = R[:, -1, 1]
    m = S < s_kon + 0.6
    def gladz(y):
        out = y.copy()
        for i in np.where(m)[0]:
            w = np.exp(-0.5 * ((S[m] - S[i]) / sigma) ** 2)
            # regresja liniowa lokalna (trzyma nachylenie na końcu dziobu)
            A = np.vstack([np.ones(m.sum()), S[m] - S[i]]).T * np.sqrt(w)[:, None]
            c = np.linalg.lstsq(A, y[m] * np.sqrt(w), rcond=None)[0]
            out[i] = c[0]
        return out
    Wg, Kg, Tg = gladz(W), gladz(K), gladz(T)
    j = int(np.argmin(abs(S - s_wz)))
    wz = R[j].copy()
    xn = wz[:, 0] / Wg[j]
    hn = (wz[:, 1] - Kg[j]) / (Tg[j] - Kg[j])
    for i in np.where(S < s_kon)[0]:
        nowy = np.stack([xn * Wg[i], Kg[i] + hn * (Tg[i] - Kg[i])], 1)
        t = 0.0 if S[i] <= s_wz else (S[i] - s_wz) / (s_kon - s_wz)
        t = t * t * (3 - 2 * t)
        R[i] = nowy * (1 - t) + R[i] * t
    return R


def pierscienie(br, S, NB, NS, obla_do=16.35, wneka_do=1.2):
    """Połówki przekrojów spróbkowane: NB odcinków stępka→obła, NS obła→grzbiet. Zwraca R[len(S), NB+NS+1, 2] i maskę obłej."""
    POL, CH = [], []
    for st in S:
        petle = br.przekroj(st)
        petla = max(petle, key=lambda P: np.ptp(P[:, 1]) * np.ptp(P[:, 0]))
        C = polowa(petla)
        if st < wneka_do:
            C = zalep_wycięcie(C)
        POL.append(C)
        o = br.ostre_w(st)
        hmid = C[0, 1] + 0.5 * (C[-1, 1] - C[0, 1])
        o = o[(o[:, 0] > 0.10) & (o[:, 1] < hmid)]
        ch = np.nan
        if len(o) and st < obla_do:
            p = o[np.argmin(o[:, 1])]
            l, dd = najblizszy_luk(C, p)
            if dd < 0.02:
                ch = l                      # długość łuku stępka→obła [m]
        CH.append(ch)
    CH = np.array(CH)
    ok = ~np.isnan(CH)
    # odrzuć fałszywe trafienia (np. dolny brzeg włazu H01 tuż przy obłej): odchyłka od mediany sąsiadów > 4 cm
    idx = np.where(ok)[0]
    for j, i in enumerate(idx):
        sas = CH[idx[max(0, j - 4):j + 5]]
        if abs(CH[i] - np.median(sas)) > 0.04:
            ok[i] = False
    LT = np.array([dlugosci(C)[-1] for C in POL])
    # obła tam, gdzie jest: łuk bezwzględny, lekko wygładzony; dalej: ułamek całego łuku jak na końcu obłej
    LC = np.interp(S, S[ok], CH[ok])
    LCw = LC.copy()
    for i in range(len(S)):
        w = np.exp(-0.5 * ((S - S[i]) / 0.08) ** 2) * ok * ((S > 10.16) == (S[i] > 10.16))
        if ok[i] and w.sum() > 0:
            LCw[i] = (w * LC).sum() / w.sum()
    fr = LCw / LT
    ost, pie = np.where(ok)[0][-1], np.where(ok)[0][0]
    for i in range(len(S)):
        if i > ost or i < pie:
            LCw[i] = fr[ost if i > ost else pie] * LT[i]
    R = np.zeros((len(S), NB + NS + 1, 2))
    for i, C in enumerate(POL):
        L = LT[i]
        lc = LCw[i]
        R[i, :NB + 1] = probkuj(C, 0, lc, NB)
        R[i, NB:] = probkuj(C, lc, L, NS)
    # obła ostra tylko w środku zakresu, gdzie ją znaleziono (dziury w wykryciu, np. przy włazie H01, też)
    ok = (S >= S[pie]) & (S <= S[ost])
    return R, ok


def wygladz_wzdluz(S, R, sigma, tau, przerwy):
    """Wygładzanie dwustronne wzdłuż s (każda linia pierścienia osobno): Gauss sigma [m] po s,
    a punkty różniące się o więcej niż ~tau [m] prawie się nie liczą — skoki (wnęka wieżyczki, redan tylny) zostają.
    `przerwy` = stacje, przez które nie wygładzamy (redan główny). Pierwszy i ostatni wiersz segmentu bez zmian."""
    gr = np.r_[-1e9, sorted(przerwy), 1e9]
    out = R.copy()
    for a, b in zip(gr[:-1], gr[1:]):
        seg = np.where((S > a) & (S <= b))[0]
        if len(seg) < 3:
            continue
        ss = S[seg]
        Rs = R[seg]
        for k, i in enumerate(seg[1:-1], 1):
            w = np.exp(-0.5 * ((ss - ss[k]) / sigma) ** 2)[:, None]
            dd = np.linalg.norm(Rs - Rs[k][None], axis=2)
            w = w * np.exp(-0.5 * (dd / tau) ** 2)
            out[i] = (w[:, :, None] * Rs).sum(0) / w.sum(0)[:, None]
    out[:, 0, 0] = 0
    out[:, -1, 0] = 0
    return out


def wygladz_w_poprzek(S, R, iteracje, stale_idx, lam=0.5, mu=-0.53):
    """Taubin (bez kurczenia) wzdłuż pierścienia, każdy wiersz osobno; iteracje(s) = liczba przebiegów dla stacji.
    stale_idx(i) = indeksy punktów, które zostają (stępka, grzbiet, obła)."""
    out = R.copy()
    for i, st in enumerate(S):
        n = int(iteracje(st))
        if n <= 0:
            continue
        P = out[i].copy()
        st_ = np.array(sorted(stale_idx(i)))
        for _ in range(n):
            for f in (lam, mu):
                L = np.zeros_like(P)
                L[1:-1] = 0.5 * (P[:-2] + P[2:]) - P[1:-1]
                L[st_] = 0
                P = P + f * L
        P[0, 0] = 0
        P[-1, 0] = 0
        out[i] = P
    return out


def wygladz_loess(S, R, sigma, przerwy):
    """Lokalna regresja kwadratowa wzdłuż s (każda linia osobno): usuwa fale, zostawia krzywiznę linii.
    sigma [m]; przez `przerwy` (redan główny) nie wygładzamy."""
    gr = np.r_[-1e9, sorted(przerwy), 1e9]
    out = R.copy()
    for a, b in zip(gr[:-1], gr[1:]):
        seg = np.where((S > a) & (S <= b))[0]
        if len(seg) < 5:
            continue
        ss = S[seg]
        Y = R[seg].reshape(len(seg), -1)
        for k, i in enumerate(seg):
            d = ss - ss[k]
            w = np.exp(-0.5 * (d / sigma) ** 2)
            m = w > 1e-3
            A = np.c_[np.ones(m.sum()), d[m], d[m] ** 2] * np.sqrt(w[m])[:, None]
            coef = np.linalg.lstsq(A, Y[m] * np.sqrt(w[m])[:, None], rcond=None)[0]
            out[i] = coef[0].reshape(R.shape[1:])
    return out


def wygladz_kadlub(S, R, ok, NB, NS):
    """Cały zestaw wygładzeń kadłuba (używany przez m05_27_kadlub.py)."""
    N = NB + NS
    R = wygladz_wzdluz(S, R, 0.10, 0.03, [10.16])
    R = wygladz_w_poprzek(S, R, lambda s: 3, lambda i: [0, NB, N] if ok[i] else [0, N])
    Rb = wygladz_wzdluz(S, R, 0.10, 0.03, [10.16])
    Rl = wygladz_loess(S, R, 0.30, [10.16, 18.345])
    # loess wszędzie poza wnęką wieżyczki (s < 1,2), redanem tylnym (18,25…18,75) i końcem ogona (s > 22,9), z łagodnym przejściem
    w = (np.clip((S - 1.15) / 0.3, 0, 1) * np.clip(np.maximum((18.20 - S) / 0.15, (S - 18.80) / 0.2), 0, 1)
         * np.clip((22.9 - S) / 0.3, 0, 1))      # koniec ogona: uskok pod wieżyczkę ogonową zostaje
    out = Rb * (1 - w)[:, None, None] + Rl * w[:, None, None]
    out[:, 0, 0] = 0
    out[:, -1, 0] = 0
    return out
