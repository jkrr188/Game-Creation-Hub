"""Startet ein Modell-Skript mit Grenzen: schreiben nur in den Ordner, zu dem es gehört (sein Spiel oder ein gemeinsamer Modell-Ordner), und in den Bilder-Ordner, kein Netz, keine anderen Programme.
los.py <skript> [args]   MODELL_DARF = erlaubte Ordner zum Schreiben, mit : getrennt. Aufruf nur aus tools/unity/modellbau.mjs."""
import os
import runpy
import sys

ERLAUBT = [os.path.realpath(p) for p in os.environ['MODELL_DARF'].split(':') if p]
GESPERRT = [os.path.realpath(p) for p in os.environ.get('MODELL_GESPERRT', '').split(':') if p]
HEIM, CACHE = os.path.realpath(os.path.expanduser('~')), os.path.realpath(os.path.expanduser('~/.cache/game-creation-hub'))
ZU = {'subprocess.Popen', 'os.system', 'os.exec', 'os.posix_spawn', 'os.fork', 'os.forkpty', 'pty.spawn', 'socket.connect', 'socket.bind', 'socket.getaddrinfo'}
AENDERN = {'os.remove', 'os.rename', 'os.rmdir', 'os.mkdir', 'os.link', 'os.symlink', 'os.truncate', 'os.chmod', 'shutil.rmtree', 'shutil.move', 'shutil.copyfile'}
drin = lambda p, o: p == o or p.startswith(o + os.sep)


def pfad(p):
    return os.path.realpath(os.path.join(os.getcwd(), os.fsdecode(p)))


def darf(p):
    if isinstance(p, int) or p is None or p == os.devnull:
        return
    q = pfad(p)
    if not any(drin(q, o) for o in ERLAUBT) or any(drin(q, o) for o in GESPERRT):
        raise PermissionError(f'Nicht erlaubt: Modell-Skripte schreiben nur in den Ordner, zu dem sie gehören, nicht nach {q}')


def wache(ereignis, a):
    if ereignis == 'open':
        p, modus, flaggen = a
        if isinstance(p, int):
            return
        if (isinstance(modus, str) and any(c in modus for c in 'wax+')) or (flaggen or 0) & (os.O_WRONLY | os.O_RDWR | os.O_CREAT | os.O_TRUNC):
            return darf(p)
        q = pfad(p)  # private Dateien im Heimordner (.ssh, .claude …) gehen Modelle nichts an
        if drin(q, HEIM) and q[len(HEIM) + 1:].startswith('.') and not drin(q, CACHE) and not any(drin(q, os.path.realpath(x)) for x in {sys.prefix, sys.base_prefix}):
            raise PermissionError('Nicht erlaubt: ' + q)
    elif ereignis in ZU:
        raise PermissionError(f'Nicht erlaubt in Modell-Skripten: {ereignis}')
    elif ereignis in AENDERN:
        for p in a[1 if ereignis in ('shutil.copyfile', 'os.link', 'os.symlink') else 0:2 if ereignis in ('os.rename', 'shutil.move', 'shutil.copyfile', 'os.link', 'os.symlink') else 1]:
            darf(p)


sys.argv = sys.argv[1:]
skript = os.path.abspath(sys.argv[0])
sys.path[:1] = [os.path.dirname(skript)]
sys.addaudithook(wache)
runpy.run_path(skript, run_name='__main__')
