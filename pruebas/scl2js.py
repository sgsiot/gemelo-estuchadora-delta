#!/usr/bin/env python3
"""Traductor minimo SCL -> JS para ejecutar las fuentes reales del PLC en node y compararlas
con el emulador. Cubre solo el subconjunto usado en PLC/*.scl (no es un compilador general)."""
import re, sys, json, glob, os

src = ''
for f in sorted(glob.glob(os.path.join(sys.argv[1], '0*'))):
    src += open(f, encoding='utf-8').read() + '\n'

TOK = re.compile(r'''\s+|//[^\n]*|\(\*.*?\*\)|"[^"]*"|'[^']*'|WSTRING\#'[^']*'|[A-Za-z_]+\#[0-9.]+|
                     \d+\.\d+(?:[Ee][+-]?\d+)?|\d+(?:[Ee][+-]?\d+)?|:=|=>|<>|<=|>=|\.\.|[#A-Za-z_][A-Za-z_0-9]*|[^\s]''', re.S | re.X)

def tokens(s):
    return [t for t in TOK.findall(s) if t.strip() and not t.startswith('//') and not t.startswith('(*')]

# ---------------------------------------------------------------- tipos y valores iniciales
types = {}
def parse_vars(toks):
    """lista de (nombre, tipo_tokens, init_tokens) desde 'a : T := v ;'"""
    out, i = [], 0
    while i < len(toks):
        if toks[i] == '{':
            while toks[i] != '}': i += 1
            i += 1; continue
        name = toks[i]; assert toks[i + 1] == ':', (name, toks[i:i + 5])
        j = i + 2; ty = []
        while toks[j] not in (';', ':='): ty.append(toks[j]); j += 1
        init = []
        if toks[j] == ':=':
            j += 1
            while toks[j] != ';': init.append(toks[j]); j += 1
        out.append((name, ty, init)); i = j + 1
    return out

def default_js(ty, init):
    t = ' '.join(ty)
    m = re.match(r'Array \[ (-?\d+) \.\. (-?\d+) \] of (.*)', t)
    if m:
        hi = int(m.group(2)); inner = m.group(3).split()
        return f'Array.from({{length:{hi + 1}}},()=>({default_js(inner, [])}))'
    if init:
        v = ' '.join(init)
        return {'TRUE': 'true', 'FALSE': 'false'}.get(v, v)
    if t.startswith('"'): return f'mk_{t.strip(chr(34))}()'
    if t in ('Bool',): return 'false'
    if t.startswith('WString') or t.startswith('String'): return '""'
    if t.startswith('STRUCT'): raise Exception('struct inline no soportado')
    return '0'

js = ['"use strict";', 'const G={}, F={};']

for m in re.finditer(r'TYPE\s+"(\w+)".*?STRUCT(.*?)END_STRUCT;\s*END_TYPE', src, re.S):
    vs = parse_vars(tokens(m.group(2)))
    js.append(f'function mk_{m.group(1)}(){{return {{' + ','.join(f'{n}:{default_js(t, i)}' for n, t, i in vs) + '};}')

for m in re.finditer(r'DATA_BLOCK\s+"(\w+)"(.*?)VAR(.*?)END_VAR', src, re.S):
    vs = parse_vars(tokens(m.group(3)))
    js.append(f'G["{m.group(1)}"]={{' + ','.join(f'{n}:{default_js(t, i)}' for n, t, i in vs) + '};')

# ---------------------------------------------------------------- funciones
BUILTIN = {'ABS': 'Math.abs', 'SQRT': 'Math.sqrt', 'SIN': 'Math.sin', 'COS': 'Math.cos', 'ATAN': 'Math.atan',
           'ACOS': 'Math.acos', 'ROUND': 'Math.round'}
CONV_ROUND = {'REAL_TO_DINT', 'LREAL_TO_DINT', 'REAL_TO_INT'}

def translate_body(toks, fname, params):
    out, i, stack = [], 0, []
    def peek(k=0): return toks[i + k] if i + k < len(toks) else None

    def expr_until(stops, start):
        """traduce tokens desde start hasta un token de stops a profundidad 0"""
        j, depth, buf = start, 0, []
        while j < len(toks):
            t = toks[j]
            if depth == 0 and t in stops: break
            if t in '([': depth += 1
            if t in ')]': depth -= 1
            j += 1
        return translate_expr(toks[start:j]), j

    while i < len(toks):
        t = toks[i]
        if t == 'IF':
            e, i = expr_until(('THEN',), i + 1); out.append(f'if ({e}) {{'); stack.append('IF'); i += 1; continue
        if t == 'ELSIF':
            e, i = expr_until(('THEN',), i + 1); out.append(f'}} else if ({e}) {{'); i += 1; continue
        if t == 'ELSE':
            if stack[-1] == 'CASE': out.append('break; } default: {')
            else: out.append('} else {')
            i += 1; continue
        if t in ('END_IF', 'END_FOR'):
            stack.pop(); out.append('}'); i += 1
            if peek() == ';': i += 1
            continue
        if t == 'FOR':
            var = translate_expr([toks[i + 1]]); assert toks[i + 2] == ':='
            a, i = expr_until(('TO',), i + 3); b, i = expr_until(('DO',), i + 1)
            out.append(f'for ({var} = {a}; {var} <= {b}; {var}++) {{'); stack.append('FOR'); i += 1; continue
        if t == 'REPEAT':
            out.append('do {'); stack.append('REPEAT'); i += 1; continue
        if t == 'UNTIL':
            e, i = expr_until(('END_REPEAT',), i + 1); out.append(f'}} while (!({e}));'); stack.pop(); i += 1
            if peek() == ';': i += 1
            continue
        if t == 'CASE':
            e, i = expr_until(('OF',), i + 1); out.append(f'switch ({e}) {{ case -99999: {{'); stack.append('CASE'); i += 1; continue
        if t == 'END_CASE':
            stack.pop(); out.append('break; } }'); i += 1
            if peek() == ';': i += 1
            continue
        if stack and stack[-1] == 'CASE' and re.fullmatch(r'\d+', t) and peek(1) == ':':
            out.append(f'break; }} case {t}: {{'); i += 2; continue
        if t == 'EXIT': out.append('break;'); i += 2; continue
        if t == 'RETURN': out.append(f'return L["{fname}"];'); i += 2; continue
        if t == ';': i += 1; continue
        # sentencia: asignacion o llamada
        j, depth = i, 0
        while True:
            if toks[j] in '([': depth += 1
            if toks[j] in ')]': depth -= 1
            if depth == 0 and toks[j] in (':=', ';'): break
            j += 1
        if toks[j] == ':=':
            lhs = translate_expr(toks[i:j]); rhs, k = expr_until((';',), j + 1)
            out.append(f'{lhs} = cp({rhs});'); i = k + 1
        else:
            e = translate_expr(toks[i:j]); out.append(e + ';'); i = j + 1
    return '\n'.join(out)

def split_args(ts):
    args, depth, cur = [], 0, []
    for t in ts:
        if t in '([': depth += 1
        if t in ')]': depth -= 1
        if t == ',' and depth == 0: args.append(cur); cur = []
        else: cur.append(t)
    if cur: args.append(cur)
    return args

def translate_expr(ts):
    out, i = [], 0
    while i < len(ts):
        t = ts[i]
        nxt = ts[i + 1] if i + 1 < len(ts) else None
        if nxt == '(' and (t.startswith('"') or t in BUILTIN or t in ('MIN', 'MAX', 'CONCAT', 'RUNTIME') or '_TO_' in t):
            # argumentos
            j, depth = i + 1, 0
            while True:
                if ts[j] in '([': depth += 1
                if ts[j] in ')]': depth -= 1
                if depth == 0: break
                j += 1
            inner = ts[i + 2:j]; args = split_args(inner)
            if t.startswith('"'):
                name = t.strip('"')
                if name == 'FC_Rnd':
                    a = translate_expr(args[0]); obj, fld = a.rsplit('.', 1)
                    out.append(f'rndRef({obj},"{fld}")')
                else:
                    ins, outs = [], []
                    for a in args:
                        if len(a) > 1 and a[1] == ':=': ins.append(f'{a[0]}:{translate_expr(a[2:])}')
                        elif len(a) > 1 and a[1] == '=>': outs.append((a[0], translate_expr(a[2:])))
                        elif a: ins.append(f'__pos:{translate_expr(a)}')
                    call = f'F["{name}"]({{{",".join(ins)}}})'
                    if outs:
                        sets = ';'.join(f'{tgt}=__r.{o}' for o, tgt in outs)
                        out.append(f'((__r)=>{{{sets};return __r.__ret;}})({call})')
                    else:
                        out.append(f'{call}.__ret')
            else:
                if t in ('MIN', 'MAX', 'CONCAT'):
                    vals = [translate_expr(a[2:]) for a in args]
                    out.append({'MIN': 'Math.min', 'MAX': 'Math.max', 'CONCAT': 'cat'}[t] + '(' + ','.join(vals) + ')')
                elif t == 'RUNTIME': out.append('runtime()')
                elif t in CONV_ROUND: out.append('Math.round(' + translate_expr(inner) + ')')
                elif t == 'DINT_TO_WSTRING': out.append('dstr(' + translate_expr(inner) + ')')
                elif t == 'BOOL_TO_DINT': out.append('((' + translate_expr(inner) + ')?1:0)')
                elif '_TO_' in t: out.append('(' + translate_expr(inner) + ')')
                else: out.append(BUILTIN[t] + '(' + translate_expr(inner) + ')')
            i = j + 1; continue
        if t.startswith('#'): out.append(f'L["{t[1:]}"]')
        elif t.startswith('"'): out.append(f'G[{t}]')
        elif t.startswith("WSTRING#"): out.append(json.dumps(t[9:-1]))
        elif re.fullmatch(r'[A-Za-z_]+#[0-9.]+', t): out.append(t.split('#')[1])
        elif t == '.': out.append('.')
        elif t == 'AND': out.append('&&')
        elif t == 'OR': out.append('||')
        elif t == 'NOT': out.append('!')
        elif t == 'MOD': out.append('%')
        elif t == '=': out.append('==')
        elif t == '<>': out.append('!=')
        elif t == 'TRUE': out.append('true')
        elif t == 'FALSE': out.append('false')
        else: out.append(t)
        i += 1
    s = ' '.join(out).replace(' . ', '.')
    return s

for m in re.finditer(r'FUNCTION\s+"(\w+)"\s*:\s*(\w+)(.*?)BEGIN(.*?)END_FUNCTION', src, re.S):
    name, ret, decl, body = m.groups()
    sections = re.findall(r'VAR(_INPUT|_OUTPUT|_IN_OUT|_TEMP| CONSTANT)?\s(.*?)END_VAR', decl, re.S)
    params, init = [], [f'"{name}":{ "false" if ret=="Bool" else "0"}']
    outs = []
    for kind, body_v in sections:
        for n, t, iv in parse_vars(tokens(body_v)):
            if kind in ('_INPUT', '_IN_OUT'): params.append(n)
            if kind == '_OUTPUT': outs.append(n)
            init.append(f'{n}:{default_js(t, iv)}')
    code = translate_body(tokens(body), name, params)
    # division entera Int/Int usada en el hueco de la caja
    code = code.replace('L["capa"] = cp(G["DB_Est"].Caja[L["c"]].N / G["DB_Par"].Columnas);',
                        'L["capa"] = cp(Math.trunc(G["DB_Est"].Caja[L["c"]].N / G["DB_Par"].Columnas));')
    pos = f'if("__pos" in A) A["{params[0]}"]=A.__pos;' if params else ''
    copyin = ''.join(f'if("{p}" in A) L["{p}"]=A["{p}"];' for p in params)
    res = '{__ret:L["%s"]%s}' % (name, ''.join(f',{o}:L["{o}"]' for o in outs))
    js.append(f'F["{name}"]=function(A){{const L={{{",".join(init)}}};{pos}{copyin}\n'
              f'(function(){{\n{code}\n}})();\nreturn {res};}};')

for m in re.finditer(r'ORGANIZATION_BLOCK\s+"(\w+)".*?BEGIN(.*?)END_ORGANIZATION_BLOCK', src, re.S):
    js.append(f'F["{m.group(1)}"]=function(){{const L={{}};\n{translate_body(tokens(m.group(2)), m.group(1), [])}\n}};')

js.append('''
function cp(v){ return (v && typeof v === "object") ? JSON.parse(JSON.stringify(v)) : v; }
function cat(a,b){ return String(a)+String(b); }
function dstr(v){ return (v>=0?" ":"")+String(v); }
let __dt=0.004; function runtime(){ return __dt; }
function rndRef(o,f){ const v=Number((BigInt(o[f])*1664525n+1013904223n)%4294967296n); o[f]=v; return Math.fround(v/4294967296); }
module.exports={G,F,setDt:(d)=>{__dt=d;}};''')
open(sys.argv[2], 'w').write('\n'.join(js))
print('ok', sys.argv[2])
