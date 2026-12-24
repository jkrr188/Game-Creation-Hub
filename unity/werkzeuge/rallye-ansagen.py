#!/usr/bin/env python3
"""Spricht die Ansagen des Beifahrers einmal vorab. Braucht: pip install sherpa-onnx numpy, dazu ffmpeg.

Stimme: Coqui VITS, trainiert mit CSS10 Deutsch (LibriVox, gemeinfrei), Modell von NeonGecko, BSD-3-Clause.
Modell: https://github.com/k2-fsa/sherpa-onnx/releases/download/tts-models/vits-coqui-de-css10.tar.bz2

Kurze Wörter gelingen der Stimme nicht immer. Darum spricht sie jede Ansage mehrmals, und eine Spracherkennung wählt die verständlichste:
https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-whisper-base.tar.bz2

Aufruf: dotnet run -c Release --project unity/werkzeuge/rallyetest -- ansagen > texte.txt
        python3 rallye-ansagen.py <modellordner> <whisper-ordner> texte.txt <zielordner>
Ziel im Projekt: Assets/Spiele/rallye/Resources/rallye/
"""
import difflib, os, re, subprocess, sys, tempfile, wave
import numpy as np
import sherpa_onnx

modell, whisper, texte, ziel = sys.argv[1:5]
os.makedirs(ziel, exist_ok=True)
def stimme(laenge, rausch):
    vits = sherpa_onnx.OfflineTtsVitsModelConfig(model=modell + '/model.onnx', tokens=modell + '/tokens.txt', lexicon='', length_scale=laenge, noise_scale=rausch, noise_scale_w=.5)
    return sherpa_onnx.OfflineTts(sherpa_onnx.OfflineTtsConfig(model=sherpa_onnx.OfflineTtsModelConfig(vits=vits, num_threads=2)))


STIMMEN = [stimme(l, r) for l, r in ((1.0, .4), (1.15, .3), (1.3, .5))]
OHR = sherpa_onnx.OfflineRecognizer.from_whisper(encoder=whisper + '/base-encoder.int8.onnx', decoder=whisper + '/base-decoder.int8.onnx', tokens=whisper + '/base-tokens.txt', language='de', num_threads=2)
ZIFFERN = dict(zip('123456', ('eins', 'zwei', 'drei', 'vier', 'fünf', 'sechs')))


def glatt(t):
    t = re.sub('[1-6]', lambda m: ZIFFERN[m[0]], t.lower())
    return re.sub('[^a-zäöüß]', '', t)


def verstanden(datei, text):
    roh = subprocess.run(['ffmpeg', '-v', 'error', '-i', datei, '-f', 'f32le', '-ar', '16000', '-ac', '1', '-'], capture_output=True).stdout
    y = np.frombuffer(roh, dtype=np.float32)
    s = OHR.create_stream()
    s.accept_waveform(16000, np.concatenate([np.zeros(4800, np.float32), y, np.zeros(8000, np.float32)]))
    OHR.decode_stream(s)
    return difflib.SequenceMatcher(None, glatt(s.result.text), glatt(text)).ratio(), len(y) / 16000, s.result.text.strip()


# Klingt wie über die Gegensprechanlage im Helm: Stille weg, schmales Band, gleiche Lautheit
ABMISCHEN = ('silenceremove=start_periods=1:start_threshold=-40dB,areverse,silenceremove=start_periods=1:start_threshold=-40dB,areverse,'
             'highpass=f=260,lowpass=f=4300,acompressor=threshold=-22dB:ratio=5:attack=4:release=90:makeup=3,volume=%sdB,alimiter=limit=.89,'
             'afade=t=in:d=0.006,apad=pad_dur=0.03')


def schreibe(ton, datei):
    y = np.array(ton.samples, dtype=np.float32)
    laut = y[np.abs(y) > .02]
    db = -15 - 20 * np.log10(np.sqrt(np.mean(laut ** 2)) + 1e-6)
    with tempfile.NamedTemporaryFile(suffix='.wav') as t:
        with wave.open(t.name, 'wb') as w:
            w.setnchannels(1), w.setsampwidth(2), w.setframerate(ton.sample_rate)
            w.writeframes((np.clip(y, -1, 1) * 32767).astype('<i2').tobytes())
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', t.name, '-af', ABMISCHEN % round(float(db), 1), '-ar', '22050', '-ac', '1', '-c:a', 'libvorbis', '-q:a', '4', datei], check=True)


for zeile in open(texte, encoding='utf-8'):
    if '|' not in zeile:
        continue
    name, text = zeile.strip().split('|')
    grund = re.sub('^(Links|Rechts|Kehre) ', r'\1, ', text.replace('Kuppe, ', 'Kuppe. ').replace(' lang', ', lang'))
    beste = None
    for st in STIMMEN:
        for satz in (text + '!', grund + '.', grund + '!', text.lower() + '.'):
            with tempfile.TemporaryDirectory() as d:
                schreibe(st.generate(satz, sid=0, speed=1.0), d + '/a.ogg')
                gut, dauer, gehoert = verstanden(d + '/a.ogg', text)
                note = gut - .12 * max(0, dauer - 1.3)      # lange Pausen kosten: Die Kurve kommt schnell
                if beste is None or note > beste[0]:
                    beste = (note, open(d + '/a.ogg', 'rb').read(), dauer, gehoert)
    open(f'{ziel}/{name}.ogg', 'wb').write(beste[1])
    print(f'{text:32} {beste[2]:.1f} s  Note {beste[0]:.2f}  gehört: {beste[3]}')
