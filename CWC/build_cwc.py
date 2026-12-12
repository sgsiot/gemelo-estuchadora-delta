"""Empaqueta el Custom Web Control: {GUID}.zip (copiar a <proyecto>\\UserFiles\\CustomControls).
Antes copia webcc.min.js (ejemplo oficial de Siemens de Custom Web Controls) a {GUID}/control/js/."""
import os, zipfile, glob
aqui = os.path.dirname(os.path.abspath(__file__))
carpeta = next(d for d in glob.glob(os.path.join(aqui, '{*}')) if os.path.isdir(d))
guid = os.path.basename(carpeta)
if not os.path.exists(os.path.join(carpeta, 'control', 'js', 'webcc.min.js')):
    print('AVISO: falta control/js/webcc.min.js -> el control arrancara en modo DEMO dentro de WinCC')
destino = os.path.join(aqui, guid + '.zip')
with zipfile.ZipFile(destino, 'w', zipfile.ZIP_DEFLATED) as z:
    for raiz, _, ficheros in os.walk(carpeta):
        for f in ficheros:
            ruta = os.path.join(raiz, f)
            z.write(ruta, os.path.relpath(ruta, carpeta).replace(os.sep, '/'))
print('Creado', destino)
