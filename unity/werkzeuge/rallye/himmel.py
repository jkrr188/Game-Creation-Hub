#!/usr/bin/env python3
"""Himmelsbilder (Poly Haven, CC0) für die Rallye: deckelt die gemalte Sonne, damit das Himmelslicht nicht ein zweites, schattenloses
Sonnenlicht enthält (die Sonne kommt als Richtungslicht aus Stimmung.cs). Aufruf: himmel.py <quelle.hdr> <ziel.hdr> [Deckel]"""
import sys

import numpy as np


def lies(p):
    b, o = open(p, 'rb').read(), 0
    while True:
        e = b.index(b'\n', o)
        z, o = b[o:e], e + 1
        if z.startswith(b'-Y'):
            h, w = int(z.split()[1]), int(z.split()[3])
            break
    A = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        o += 4
        for k in range(4):
            x = 0
            while x < w:
                n = b[o]
                o += 1
                if n > 128:
                    A[y, x:x + n - 128, k] = b[o]
                    o += 1
                    x += n - 128
                else:
                    A[y, x:x + n, k] = np.frombuffer(b, np.uint8, n, o)
                    o += n
                    x += n
    return A[..., :3] * np.exp2(A[..., 3:].astype(float) - 136)


def schreib(p, I):
    h, w, _ = I.shape
    m = I.max(2)
    e = np.where(m > 1e-32, np.floor(np.log2(np.maximum(m, 1e-32))) + 1, -128)
    A = np.dstack([np.clip(I * np.exp2(8 - e)[..., None], 0, 255), e + 128]).astype(np.uint8)
    o = bytearray(b'#?RADIANCE\nFORMAT=32-bit_rle_rgbe\n\n-Y %d +X %d\n' % (h, w))
    for y in range(h):
        o += bytes((2, 2, w >> 8, w & 255))
        for k in range(4):
            r, x = A[y, :, k], 0
            grenze = np.append(np.flatnonzero(np.diff(r)) + 1, w)
            laeufe, a = [], 0
            for g in grenze:
                laeufe.append((a, g - a))
                a = g
            lit = bytearray()

            def raus():
                for i in range(0, len(lit), 128):
                    t = lit[i:i + 128]
                    o.append(len(t))
                    o.extend(t)
                lit.clear()

            for a, n in laeufe:
                if n < 4:
                    lit.extend(r[a:a + n].tobytes())
                    continue
                raus()
                while n > 0:
                    q = min(n, 127)
                    o.extend((128 + q, int(r[a])))
                    n -= q
            raus()
    open(p, 'wb').write(o)


if __name__ == '__main__':
    I = lies(sys.argv[1])
    deckel = float(sys.argv[3]) if len(sys.argv) > 3 else 12
    h, w, _ = I.shape
    L = I @ [.2126, .7152, .0722]
    f = np.where(L > deckel, deckel * (1 + .02 * np.log(np.maximum(L / deckel, 1))) / np.maximum(L, 1e-9), 1)
    I = I * f[..., None]
    schreib(sys.argv[2], I)
    th = (np.arange(h) + .5) / h * np.pi
    E = ((I @ [.2126, .7152, .0722]) * (np.sin(th) * np.maximum(np.cos(th), 0) * np.pi / h * 2 * np.pi / w)[:, None]).sum()
    print(sys.argv[2], w, 'Lux im Bild', round(E, 2), 'Horizont / Lux', (np.median(I[int(h * .46):h // 2], (0, 1)) / E).round(3))
