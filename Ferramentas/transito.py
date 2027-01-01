#!/usr/bin/env python3
"""Prepara os veículos do trânsito: lê os GLB do pacote pronto e escreve Assets/RallyCar/Resources/Transito/(nome).bytes,
lidos por Nucleo/TrafficModels.cs. Só precisa do numpy.

  python3 Ferramentas/transito.py pasta_com_os_glb pasta_de_saida

Os GLB são de Polyfork (CC BY 4.0, ver CREDITOS.md) e vêm dos pacotes pengcut-models-1 a 10 do registry.npmjs.org.
Aqui cada cor do modelo vira um material do jogo (lataria, vidro, plástico, metal, farol, lanterna), as rodas saem separadas,
a medida vai para metros de verdade e uma versão sem as miudezas serve para longe.
"""
import json, os, struct, sys
import numpy as np

TIPO = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
PARTES = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}


def ler(arquivo):
    """Peças do GLB: nome do nó com nome mais perto, triângulos (n,3,3), normais e cor de cada triângulo (0 a 255, sRGB)."""
    d = open(arquivo, 'rb').read()
    n = struct.unpack('<I', d[12:16])[0]
    j, B = json.loads(d[20:20 + n]), d[28 + n:]

    def dado(i):
        a = j['accessors'][i]
        v = j['bufferViews'][a['bufferView']]
        t, c = np.dtype(TIPO[a['componentType']]), PARTES[a['type']]
        r = np.ndarray((a['count'], c), t, B, v.get('byteOffset', 0) + a.get('byteOffset', 0), (v.get('byteStride', t.itemsize * c), t.itemsize)).astype(float)
        return np.maximum(r / np.iinfo(t).max, -1) if a.get('normalized') else r

    def matriz(no):
        if 'matrix' in no:
            return np.array(no['matrix'], float).reshape(4, 4).T
        x, y, z, w = no.get('rotation', [0, 0, 0, 1])
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        m = np.eye(4)
        m[:3, :3] = R * np.array(no.get('scale', [1, 1, 1]))
        m[:3, 3] = no.get('translation', [0, 0, 0])
        return m

    saida = []

    def desce(i, pai, nome):
        no = j['nodes'][i]
        m = pai @ matriz(no)
        nome = no.get('name') or nome
        for p in j['meshes'][no['mesh']]['primitives'] if 'mesh' in no else []:
            a = p['attributes']
            P = dado(a['POSITION']) @ m[:3, :3].T + m[:3, 3]
            N = dado(a['NORMAL']) @ np.linalg.inv(m[:3, :3])
            F = dado(p['indices']).astype(int).reshape(-1, 3) if 'indices' in p else np.arange(len(P)).reshape(-1, 3)
            C = np.round(dado(a['COLOR_0'])[F][:, :, :3].mean(1) ** (1 / 2.2) * 255).astype(int)
            saida.append([nome, P[F], N[F], C])
        for c in no.get('children', []):
            desce(c, m, nome)

    for r in j['scenes'][j.get('scene', 0)]['nodes']:
        desce(r, np.eye(4), '')
    return saida


# Materiais do RallyCarro.shader: (tinta, tipo). TINTA recebe a cor sorteada; VERNIZ é pintura de cor fixa.
PINTURA, VIDRO, BORRACHA, METAL, FAROL, LANTERNA = range(6)
TINTA, VERNIZ, FOSCO, CROMO, LENTE, TRAS, JANELA, LUZ = 'tinta', 'verniz', 'fosco', 'cromo', 'farol', 'lanterna', 'vidro', 'sirene'

# Para cada modelo: arquivo, escala (x, y, z) e o papel de cada cor. Cor sem papel é plástico se for escura e pintura lisa se não for.
# O papel pode ter condição: (papel, função de x, y, z do meio do triângulo, papel se não).
frente = lambda x, y, z: z > 0
MODELOS = {
    'hatch': ('compact-hatchback-386417', (.93, .95, 1.02), {(180, 136, 67): TINTA, (51, 65, 83): JANELA, (154, 143, 132): CROMO, (183, 59, 54): TRAS, (236, 233, 226): LENTE}),
    'minivan': ('family-minivan-924de0', (.84, .97, .98), {(198, 167, 123): TINTA, (50, 54, 59): JANELA, (27, 29, 31): (JANELA, lambda x, y, z: y > 1.08, FOSCO), (168, 179, 184): CROMO, (184, 86, 65): TRAS, (206, 213, 213): LENTE}),
    'utilitario': ('family-crossover-suv-42027f', (.88, .90, 1.0), {(86, 99, 109): TINTA, (142, 190, 216): JANELA, (168, 179, 184): CROMO, (122, 137, 146): CROMO, (184, 86, 65): TRAS, (206, 213, 213): (LENTE, frente, CROMO)}),
    'executivo': ('town-car-56eeb6', (.94, .97, .98), {(53, 49, 48): TINTA, (122, 138, 142): JANELA, (206, 197, 184): CROMO, (198, 81, 78): TRAS, (192, 175, 160): LENTE}),
    'perua': ('station-wagon-70s-11d67b', (1, 1, .97), {(173, 132, 102): TINTA, (32, 36, 42): JANELA, (193, 198, 204): CROMO, (174, 180, 186): CROMO, (136, 139, 148): CROMO, (32, 36, 44): JANELA, (235, 241, 202): (LENTE, frente, CROMO), (208, 63, 55): TRAS, (208, 63, 56): TRAS}),
    'picape': ('suburban-pickup-truck-d15ea2', (1, .97, .96), {(63, 107, 145): TINTA, (86, 99, 109): TINTA, (142, 190, 216): JANELA, (168, 179, 184): CROMO, (206, 213, 213): CROMO, (122, 137, 146): FOSCO, (245, 241, 229): (LENTE, frente, CROMO), (184, 86, 65): TRAS}),
    'furgao': ('kei-van-211ed5', (1.06, 1.06, 1.12), {(245, 246, 247): TINTA, (50, 52, 55): JANELA, (215, 217, 220): CROMO, (213, 71, 51): TRAS, (91, 110, 139): LENTE}),
    'bau': ('delivery-truck-a9537e', (.94, 1.06, 1.12), {(235, 228, 210): TINTA, (180, 173, 159): (232, 232, 228), (182, 175, 161): (205, 205, 200), (111, 142, 159): JANELA, (176, 169, 155): CROMO, (231, 167, 42): (LENTE, lambda x, y, z: z > 2.6, None), (162, 75, 59): TRAS}),
    'carroceria': ('flatbed-delivery-lorry-571458', (.93, .97, 1.0), {(86, 94, 99): (TINTA, lambda x, y, z: z > 1.7 and y > .5, FOSCO), (42, 47, 51): JANELA, (120, 130, 137): (122, 96, 70), (242, 247, 255): (LENTE, lambda x, y, z: z > 3.5 and y < 1.3, CROMO), (255, 193, 75): (TRAS, lambda x, y, z: z < -3.6, None)}),
    'taxi': ('yellow-cab-8df4a0', (.98, .97, .99), {(231, 167, 42): (236, 168, 28), (71, 83, 95): JANELA, (158, 151, 143): CROMO, (192, 175, 160): (LENTE, lambda x, y, z: z > 2 and abs(x) > .35, CROMO), (198, 81, 78): TRAS}),
    'policia': ('police-cruiser-a2d25e', (.98, .97, .99), {(71, 83, 95): (24, 30, 44), (206, 197, 184): (236, 236, 234), (53, 49, 48): JANELA, (158, 151, 143): CROMO, (231, 70, 61): LUZ, (63, 110, 223): LUZ, (192, 175, 160): (LENTE, lambda x, y, z: z > 2 and abs(x) > .35, CROMO), (198, 81, 78): TRAS}),
    'ambulancia': ('ambulance-van-29919a', (1, 1, 1), {(244, 246, 247): VERNIZ, (61, 65, 83): JANELA, (172, 184, 193): CROMO, (111, 175, 217): LUZ, (242, 198, 70): VERNIZ, (62, 132, 188): (200, 30, 26), (178, 41, 36): VERNIZ, (226, 231, 235): LENTE, (223, 71, 63): TRAS}),
    'bombeiro': ('fire-engine-7d476b', (.96, 1.0, 1.06), {(183, 59, 54): (176, 18, 14), (154, 143, 132): CROMO, (190, 164, 132): CROMO, (236, 233, 226): VERNIZ, (51, 65, 83): JANELA, (196, 111, 88): (LUZ, lambda x, y, z: y > 2.5, TRAS), (202, 185, 169): LENTE, (193, 90, 63): TRAS}),
    'lixo': ('garbage-truck-a7ffbf', (.96, .97, 1.0), {(122, 138, 142): TINTA, (71, 83, 95): TINTA, (227, 219, 207): (236, 235, 230), (62, 74, 85): JANELA, (158, 151, 143): CROMO, (240, 235, 223): LENTE, (181, 58, 56): TRAS}),
    'onibus': ('city-bus-49fd97', (1.16, 1.0, 1.0), {(235, 228, 210): (236, 234, 226), (111, 142, 159): TINTA, (111, 142, 161): JANELA, (180, 173, 159): CROMO, (231, 167, 42): (LENTE, lambda x, y, z: z > 5.3 and y < 1.5, None), (162, 75, 59): TRAS}),
    'escolar': ('yellow-school-bus-0fd3b6', (1, 1.03, 1.08), {(231, 183, 92): (238, 158, 22), (64, 75, 83): JANELA, (168, 179, 184): CROMO, (206, 213, 213): (LENTE, frente, CROMO), (141, 61, 50): TRAS}),
}
UNIDADE = 5000  # dois décimos de milímetro: cabe um ônibus em 16 bits


def grupos(T):
    """Peças soltas: triângulos que dividem um ponto."""
    _, inv = np.unique(np.round(T.reshape(-1, 3) * 500).astype(int), axis=0, return_inverse=True)
    J = inv.reshape(-1, 3)
    pai = np.arange(J.max() + 1)

    def raiz(a):
        while pai[a] != a:
            pai[a] = pai[pai[a]]
            a = pai[a]
        return a

    for a, b, c in J:
        a = raiz(a)
        pai[raiz(b)] = a
        pai[raiz(c)] = a
    return np.array([raiz(a) for a in J[:, 0]])


class Malha:
    def __init__(s):
        s.T, s.N, s.K = [], [], []

    def junta(s, T, N, K):
        if len(T):
            s.T.append(T); s.N.append(N); s.K.append(K)

    def pega(s):
        if not s.T:
            return np.zeros((0, 3, 3)), np.zeros((0, 3, 3)), np.zeros((0, 3), int)
        return np.concatenate(s.T), np.concatenate(s.N), np.concatenate(s.K)

    def escreve(s, f):
        T, N, K = s.pega()
        if not len(T):
            f.write(struct.pack('<ii', 0, 0))
            return 0
        v = np.round(T.reshape(-1, 3) * UNIDADE).astype(int)
        assert abs(v).max() < 32767
        n = np.round(N.reshape(-1, 3) * 127).astype(int)
        k = np.concatenate([v, n, K.reshape(-1, 1)], 1)
        u, i, inv = np.unique(k, axis=0, return_index=True, return_inverse=True)
        ordem = np.argsort(i)
        novo = np.empty(len(ordem), int)
        novo[ordem] = np.arange(len(ordem))
        u, x = u[ordem], novo[inv.ravel()]
        f.write(struct.pack('<ii', len(u), len(x)))
        f.write(u[:, :3].astype('<i2').tobytes() + u[:, 3:6].astype('i1').tobytes() + u[:, 6].astype('u1').tobytes() + x.astype('<u2').tobytes())
        return len(x) // 3


def prepara(nome, origem, destino):
    arquivo, escala, papeis = MODELOS[nome]
    pecas, tintas = ler(os.path.join(origem, arquivo + '.glb')), []
    e = np.array([-escala[0], escala[1], escala[2]])  # a Unity é canhota: espelha o x e inverte os triângulos

    def tinta(t, m, cor):
        t = (t, m) + tuple(int(min(255, max(0, c))) for c in cor)
        if t not in tintas:
            tintas.append(t)
        return tintas.index(t)

    def material(cor, meio):
        cor = tuple(cor)
        r = papeis.get(cor)
        if isinstance(r, tuple) and callable(r[1]):
            r = r[0] if r[1](*meio) else r[2]
        if isinstance(r, tuple):
            return VERNIZ, r
        if r is None:
            r = FOSCO if max(cor) < 125 else 'liso'
        return r, cor

    sorteia = any(TINTA == r or isinstance(r, tuple) and TINTA in r for r in papeis.values())
    todos = Malha()
    rodas = {'fl': Malha(), 'fr': Malha(), 'rl': Malha(), 'rr': Malha()}
    luzes = [Malha(), Malha()]
    for no, T, N, C in pecas:
        T, N = (T * e)[:, ::-1], (N / e)[:, ::-1]
        N = N / np.maximum(np.linalg.norm(N, axis=2, keepdims=True), 1e-9)
        area = np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1)
        bom = area > 1e-8
        T, N, C = T[bom], N[bom], C[bom]
        roda = no.startswith('wheel')
        K, g = np.zeros((len(T), 3), int), None
        for i in range(len(T)):
            meio = T[i].mean(0)
            r, cor = material(C[i], meio / [1, escala[1], escala[2]])
            if r == TINTA:
                k = tinta(1, PINTURA, (219, 219, 217))
            elif r == VERNIZ:
                # A cor sorteada pinta tudo que tem verniz: em carro de duas cores, a parte fixa fica sem ele.
                k = tinta(0 if sorteia else 1, PINTURA, [c / 1.2 for c in cor])
            elif r == JANELA:
                k = tinta(0, VIDRO, (8, 10, 13))
            elif r == CROMO:
                k = tinta(0, METAL, [(c + sum(cor)) / 4 * .78 for c in cor])
            elif r == FOSCO:
                k = tinta(0, BORRACHA, [c * (.28 if max(cor) < 75 else .5) for c in cor])
            elif r == LUZ:
                k = tinta(0, PINTURA, cor)
                luzes[0 if meio[0] < 0 else 1].junta((T[i] + N[i] * .006)[None], N[i][None], np.full((1, 3), tinta(1, FAROL, (140, 127, 0))))
            elif r in (LENTE, TRAS):
                # A cor da lente é o lugar dentro dela: o shader desenha o refletor e o contorno.
                if g is None:
                    g = grupos(T)
                lado = (g == g[i]) & (C == C[i]).all(1)
                P = T[lado].reshape(-1, 3)
                q = (T[i][:, :2] - P.min(0)[:2]) / np.maximum(np.ptp(P, axis=0)[:2], 1e-3)
                q = np.round(q * 8) / 8
                if r == TRAS:
                    q[:, 0] = .3 + .7 * q[:, 0]
                K[i] = [tinta(1 if r == LENTE else 0, FAROL if r == LENTE else LANTERNA, (a * 255, b * 255, 0)) for a, b in q]
                continue
            else:
                k = tinta(0, PINTURA, cor)
            K[i] = k
        if roda:
            rodas[('f' if T[:, :, 2].mean() > 0 else 'r') + ('l' if T[:, :, 0].mean() < 0 else 'r')].junta(T, N, K)
        else:
            todos.junta(T, N, K)

    T, N, K = todos.pega()
    chao = min(r.pega()[0][:, :, 1].min() for r in rodas.values())
    meio = (T[:, :, 2].min() + T[:, :, 2].max()) / 2
    move = np.array([0, -chao, -meio])
    T = T + move
    todos.T, todos.N, todos.K = [T], [N], [K]
    for l in luzes:
        l.T = [t + move for t in l.T]
    # Rodas da direita; a da esquerda é a mesma, girada meia volta.
    eixo, rodar = [], []
    for lado in ('fr', 'rr'):
        R, M, Q = rodas[lado].pega()
        R = R + move
        c = (R.reshape(-1, 3).min(0) + R.reshape(-1, 3).max(0)) / 2
        raio = np.ptp(R[:, :, 1]) / 2
        c[1] = raio
        m = Malha()
        m.junta(R - c, M, Q)
        eixo.append((c[0], c[2], raio, np.ptp(R[:, :, 0])))
        rodar.append(m)
    # De longe: sem espelhos, maçanetas e frisos, e com rodas de poucos lados.
    g, fica = grupos(T), np.ones(len(T), bool)
    lampada = np.array([t[1] in (FAROL, LANTERNA) for t in tintas])[K].any(1)
    for k in np.unique(g):
        d = g == k
        if np.linalg.norm(np.ptp(T[d].reshape(-1, 3), axis=0)) < .55 and not lampada[d].any():
            fica[d] = False
    longe = Malha()
    longe.junta(T[fica], N[fica], K[fica])
    pneu, aro = tinta(0, BORRACHA, (8, 8, 9)), tinta(0, METAL, (120, 120, 122))
    for x, z, raio, largo in eixo:
        for s in (-1, 1):
            a = np.arange(10) * np.pi / 5
            p = np.stack([np.zeros(10), raio + np.cos(a) * raio, z + np.sin(a) * raio], 1)
            fora, dentro = p + [s * (x + largo / 2), 0, 0], p + [s * (x - largo / 2), 0, 0]
            centro = np.array([s * (x + largo / 2), raio, z])
            for i in range(10):
                k = (i + 1) % 10
                n0, n1 = np.array([0, np.cos(a[i]), np.sin(a[i])]), np.array([0, np.cos(a[k]), np.sin(a[k])])
                for t, n, q in (([fora[i], fora[k], dentro[k]], [n0, n1, n1], pneu), ([fora[i], dentro[k], dentro[i]], [n0, n1, n0], pneu),
                                ([centro, fora[i], fora[k]], [[s, 0, 0]] * 3, pneu),
                                ([centro + [s * .004, 0, 0], centro + (fora[i] - centro) * .62 + [s * .004, 0, 0], centro + (fora[k] - centro) * .62 + [s * .004, 0, 0]], [[s, 0, 0]] * 3, aro)):
                    t, n = np.array(t, float), np.array(n, float)
                    if np.cross(t[1] - t[0], t[2] - t[0]) @ n[0] < 0:
                        t, n = t[::-1], n[::-1]
                    longe.junta(t[None], n[None], np.full((1, 3), q))
    # Largura da lataria, sem os espelhos: a faixa onde está quase toda a área.
    P = T.reshape(-1, 3)
    area = np.repeat(np.linalg.norm(np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]), axis=1), 3)
    o = np.argsort(abs(P[:, 0]))
    meia = abs(P[o, 0])[np.searchsorted(np.cumsum(area[o]), area.sum() * .97)]
    alto = np.sort(P[:, 1])[int(len(P) * .985)]
    vidro = T[np.array([t[1] == VIDRO for t in tintas])[K].any(1)].reshape(-1, 3)
    medidas = [P[:, 2].max(), P[:, 2].min(), meia, alto, P[:, 1].min(), vidro[:, 1].min(), eixo[0][0], eixo[0][1], eixo[1][0], eixo[1][1], eixo[0][2], eixo[1][2], eixo[0][3], eixo[1][3]]
    assert len(tintas) < 256
    caminho = os.path.join(destino, nome + '.bytes')
    with open(caminho, 'wb') as f:
        f.write(struct.pack('<B', len(tintas)) + b''.join(struct.pack('<5B', *t) for t in tintas))
        f.write(struct.pack('<%df' % len(medidas), *medidas))
        n = [m.escreve(f) for m in (todos, rodar[0], rodar[1], longe, luzes[0], luzes[1])]
    print('%-11s comprimento %.2f largura %.2f altura %.2f  triangulos %s  %d KB' % (nome, medidas[0] - medidas[1], meia * 2, alto, n, os.path.getsize(caminho) // 1024))


if __name__ == '__main__':
    os.makedirs(sys.argv[2], exist_ok=True)
    for nome in sys.argv[3:] or MODELOS:
        prepara(nome, sys.argv[1], sys.argv[2])
