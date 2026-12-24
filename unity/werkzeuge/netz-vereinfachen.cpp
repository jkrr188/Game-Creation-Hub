// Weniger Dreiecke bei gleicher Form: Kanten mit dem kleinsten Formfehler zuerst zusammenziehen (Quadriken). Punkte bleiben Originalpunkte, UV- und Kantennähte bleiben heil.
// Eingabe (stdin, binär): uint32 punkte, dreiecke, ziel; double xyz[]; uint32 ort[] (gleicher Ort = gleiche Nummer, je Teil eigen); uint32 dreieck[]. Ausgabe: uint32 dreiecke, dann Originalnummern der Punkte je Dreieck.
#include <cstdio>
#include <cstdint>
#include <cmath>
#include <vector>
#include <queue>
#include <map>
#include <algorithm>
using namespace std; typedef uint32_t u; struct V { double x, y, z; };
static V sub(V a, V b) { return {a.x - b.x, a.y - b.y, a.z - b.z}; } static V kr(V a, V b) { return {a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x}; } static double sk(V a, V b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
struct Q { double a[10] = {0}; void ebene(V n, double d, double w) { double v[4] = {n.x, n.y, n.z, d}; int k = 0; for (int i = 0; i < 4; i++) for (int j = i; j < 4; j++) a[k++] += w * v[i] * v[j]; } void plus(const Q &o) { for (int i = 0; i < 10; i++) a[i] += o.a[i]; }
  double bei(V p) const { return a[0] * p.x * p.x + 2 * a[1] * p.x * p.y + 2 * a[2] * p.x * p.z + 2 * a[3] * p.x + a[4] * p.y * p.y + 2 * a[5] * p.y * p.z + 2 * a[6] * p.y + a[7] * p.z * p.z + 2 * a[8] * p.z + a[9]; } };
struct K { double c; u a, b, va, vb; bool operator<(const K &o) const { return c > o.c; } };
template <class T> static void rein(vector<T> &v) { if (fread(v.data(), sizeof(T), v.size(), stdin) != v.size()) exit(1); }
int main() {
  u kopf[3]; if (fread(kopf, 4, 3, stdin) != 3) return 1; u n = kopf[0], m = kopf[1], ziel = kopf[2]; vector<V> p(n); rein(p); vector<u> ort(n), d(3 * (size_t)m); rein(ort); rein(d);
  u no = *max_element(ort.begin(), ort.end()) + 1; vector<V> P(no); for (u i = 0; i < n; i++) P[ort[i]] = p[i]; vector<Q> q(no); vector<vector<u>> an(no); vector<char> lebt(m, 1), weg(no, 0); vector<u> ver(no, 0); u da = 0;
  map<pair<u, u>, int> kanten, naht; auto O = [&](u t, int k) { return ort[d[3 * t + k]]; };
  for (u t = 0; t < m; t++) { u a = O(t, 0), b = O(t, 1), c = O(t, 2); if (a == b || b == c || a == c) { lebt[t] = 0; continue; } da++; V N = kr(sub(P[b], P[a]), sub(P[c], P[a])); double l = sqrt(sk(N, N)); if (l > 0) { N = {N.x / l, N.y / l, N.z / l}; Q e; e.ebene(N, -sk(N, P[a]), l + 1e-9); for (u x : {a, b, c}) q[x].plus(e); } for (int k = 0; k < 3; k++) { an[O(t, k)].push_back(t); u x = d[3 * t + k], y = d[3 * t + (k + 1) % 3]; kanten[minmax(ort[x], ort[y])]++; naht[minmax(x, y)]++; } }
  for (u t = 0; t < m; t++) if (lebt[t]) for (int k = 0; k < 3; k++) { u x = d[3 * t + k], y = d[3 * t + (k + 1) % 3]; if (naht[minmax(x, y)] != 1) continue; double w = kanten[minmax(ort[x], ort[y])] == 1 ? 10 : 1; V A = P[ort[x]], B = P[ort[y]], N = kr(sub(P[O(t, 1)], P[O(t, 0)]), sub(P[O(t, 2)], P[O(t, 0)])), E = sub(B, A), R = kr(E, N); double l = sqrt(sk(R, R)); if (l <= 0) continue; R = {R.x / l, R.y / l, R.z / l}; Q e; e.ebene(R, -sk(R, A), w * sk(E, E)); q[ort[x]].plus(e); q[ort[y]].plus(e); }
  map<pair<u, u>, int>().swap(naht); priority_queue<K> pq; auto rein2 = [&](u a, u b) { Q s = q[a]; s.plus(q[b]); double L = sk(sub(P[a], P[b]), sub(P[a], P[b])); pq.push({max(0., s.bei(P[b])) + 1e-12 * L, a, b, ver[a], ver[b]}); };
  for (auto &e : kanten) { rein2(e.first.first, e.first.second); rein2(e.first.second, e.first.first); }
  vector<pair<u, u>> um;
  while (da > ziel && !pq.empty()) {
    K k = pq.top(); pq.pop(); u a = k.a, b = k.b; if (weg[a] || weg[b] || ver[a] != k.va || ver[b] != k.vb) continue; um.clear(); bool ok = true;
    for (u t : an[a]) if (lebt[t]) { int ia = -1, ib = -1; for (int i = 0; i < 3; i++) { if (O(t, i) == a) ia = i; if (O(t, i) == b) ib = i; } if (ib >= 0) um.push_back({d[3 * t + ia], d[3 * t + ib]}); }
    if (um.empty()) continue; auto nach = [&](u w) { for (auto &x : um) if (x.first == w) return (long)x.second; return -1L; };
    for (u t : an[a]) if (lebt[t] && ok) { int ia = -1; bool mit = false; for (int i = 0; i < 3; i++) { if (O(t, i) == a) ia = i; if (O(t, i) == b) mit = true; } if (mit) continue; if (nach(d[3 * t + ia]) < 0) { ok = false; break; } V x = P[O(t, (ia + 1) % 3)], y = P[O(t, (ia + 2) % 3)], v = kr(sub(x, P[a]), sub(y, P[a])), w = kr(sub(x, P[b]), sub(y, P[b])); double lv = sk(v, v), lw = sk(w, w); if (lw < 1e-24 || sk(v, w) < .35 * sqrt(lv * lw)) ok = false; }
    if (!ok) continue; vector<u> rest;
    for (u t : an[a]) if (lebt[t]) { bool mit = false; for (int i = 0; i < 3; i++) mit |= O(t, i) == b; if (mit) { lebt[t] = 0; da--; continue; } for (int i = 0; i < 3; i++) if (O(t, i) == a) d[3 * t + i] = (u)nach(d[3 * t + i]); an[b].push_back(t); }
    weg[a] = 1; an[a].clear(); q[b].plus(q[a]); ver[b]++; for (u t : an[b]) if (lebt[t]) rest.push_back(t); an[b] = rest; vector<u> nb; for (u t : rest) for (int i = 0; i < 3; i++) if (O(t, i) != b) nb.push_back(O(t, i)); sort(nb.begin(), nb.end()); nb.erase(unique(nb.begin(), nb.end()), nb.end()); for (u x : nb) { rein2(b, x); rein2(x, b); }
  }
  fwrite(&m, 4, 1, stdout); for (u t = 0; t < m; t++) { u leer[3] = {~0u, ~0u, ~0u}; fwrite(lebt[t] ? &d[3 * t] : leer, 4, 3, stdout); }
}
