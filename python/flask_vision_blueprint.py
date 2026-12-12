"""Blueprint opcional para vuestra app Flask: publica en el PLC lo que detecte vuestra camara.

    from flask_vision_blueprint import crear_blueprint
    app.register_blueprint(crear_blueprint('192.168.0.1'), url_prefix='/vision/plc')

  GET  /vision/plc/estado          -> {"trig": ..., "enc": ..., "latido": ...}
  POST /vision/plc/resultado       {"trig": 123, "objetos": [[x, y, rot, score], ...]}
"""
from threading import Lock
from flask import Blueprint, jsonify, request
from plc_vision_bridge import VisionPlc


def crear_blueprint(ip, slot=1):
    bp = Blueprint('vision_plc', __name__)
    plc = {'c': None}
    lock = Lock()

    def cliente():
        if plc['c'] is None:
            plc['c'] = VisionPlc(ip, slot=slot)
        return plc['c']

    @bp.get('/estado')
    def estado():
        with lock:
            trig, enc, latido = cliente().leer_disparo()
        return jsonify(trig=trig, enc=enc, latido=latido)

    @bp.post('/resultado')
    def resultado():
        d = request.get_json(force=True)
        with lock:
            cliente().publicar(d.get('objetos', []), d['trig'])
        return jsonify(ok=True)

    return bp
