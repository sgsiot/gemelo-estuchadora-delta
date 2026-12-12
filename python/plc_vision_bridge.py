"""Puente entre vuestra vision (Python/Flask) y el gemelo de la estuchadora: DB300 "DB_VisionIF".

Requisitos: pip install python-snap7
  - En el PLC: Proteccion y seguridad > permitir acceso PUT/GET. DB300 ya es de acceso estandar.
  - Con PLCSIM hace falta PLCSIM Advanced (PLCSIM "normal" no admite Snap7): ahi deja FuenteVision = 0.
  - En el HMI (pantalla Vision y ajustes) pon 'Vision (0 PLC, 1 externa)' = 1.

Protocolo (offsets en bytes, big-endian):
   0 TrigId DInt     PLC sube +1 en cada disparo (cada PasoDisparo mm de cinta)
   4 TrigEncCnt DInt encoder latcheado en ese disparo (0,05 mm/cuenta), solo informativo
   8 Latido DInt     PLC, +1 cada ciclo
  12 ResTrigId DInt  vision: disparo al que corresponde el resultado
  16 ResSeq DInt     vision: +1 cada vez que publica (el PLC detecta el cambio)
  20 Cnt Int         numero de objetos (0..8)
  24 Obj[i]          X, Y, Rot, Score (Real) = 16 bytes; i = 0..7
X, Y en mm desde el centro de la imagen (X en el sentido de la cinta, Y hacia el operario), Rot en grados.
El PLC asocia cada resultado al encoder del disparo ResTrigId, asi que la latencia de la vision no importa
mientras no pasen mas de 15 disparos.
"""
import struct
import time

DB = 300
OFF_TRIG, OFF_ENC, OFF_LATIDO, OFF_RESTRIG, OFF_SEQ, OFF_CNT, OFF_OBJ = 0, 4, 8, 12, 16, 20, 24
MAX_OBJ = 8


class VisionPlc:
    def __init__(self, ip, rack=0, slot=1, db=DB):
        import snap7
        self.db = db
        self.cli = snap7.client.Client()
        self.cli.connect(ip, rack, slot)
        self._seq = struct.unpack('>i', self.cli.db_read(db, OFF_SEQ, 4))[0]

    def leer_disparo(self):
        """(TrigId, TrigEncCnt, Latido)"""
        return struct.unpack('>iii', self.cli.db_read(self.db, OFF_TRIG, 12))

    def esperar_disparo(self, ultimo, timeout=5.0, periodo=0.002):
        """Espera a que TrigId cambie respecto a 'ultimo'. Devuelve el nuevo TrigId o None."""
        t0 = time.time()
        while time.time() - t0 < timeout:
            trig = self.leer_disparo()[0]
            if trig != ultimo:
                return trig
            time.sleep(periodo)
        return None

    def publicar(self, objetos, trig_id):
        """objetos: lista de (x_mm, y_mm, rot_grados[, score]) respecto al centro de la imagen."""
        objetos = list(objetos)[:MAX_OBJ]
        datos = bytearray(4 + 4 + 4 + MAX_OBJ * 16)            # ResTrigId, ResSeq, Cnt+Reserva, Obj[]
        struct.pack_into('>i', datos, 0, int(trig_id))
        struct.pack_into('>hh', datos, 8, len(objetos), 0)
        for i, o in enumerate(objetos):
            x, y, rot = o[0], o[1], o[2]
            score = o[3] if len(o) > 3 else 1.0
            struct.pack_into('>ffff', datos, 12 + i * 16, x, y, rot, score)
        # primero los datos y el ResTrigId; ResSeq al final para que el PLC nunca lea un resultado a medias
        self._seq = (self._seq + 1) & 0x7FFFFFFF
        self.cli.db_write(self.db, OFF_CNT, datos[8:])
        self.cli.db_write(self.db, OFF_RESTRIG, datos[0:4])
        self.cli.db_write(self.db, OFF_SEQ, struct.pack('>i', self._seq))

    def cerrar(self):
        self.cli.disconnect()


def bucle(plc, detectar):
    """Bucle tipico: en cada disparo del PLC hace la foto (o la toma de la camara con trigger HW),
    llama a detectar() -> [(x, y, rot, score), ...] y publica el resultado."""
    ultimo = plc.leer_disparo()[0]
    while True:
        trig = plc.esperar_disparo(ultimo)
        if trig is None:
            continue
        ultimo = trig
        plc.publicar(detectar(trig), trig)


if __name__ == '__main__':
    import argparse
    import random
    ap = argparse.ArgumentParser(description='Prueba del puente: publica detecciones aleatorias en cada disparo')
    ap.add_argument('ip')
    ap.add_argument('--slot', type=int, default=1)
    a = ap.parse_args()
    plc = VisionPlc(a.ip, slot=a.slot)
    print('Conectado. TrigId actual:', plc.leer_disparo()[0])

    def falsa(trig):
        n = random.randint(0, 2)
        return [(random.uniform(-150, 150), random.uniform(-40, 40), random.uniform(-10, 10), 0.9) for _ in range(n)]
    try:
        bucle(plc, falsa)
    finally:
        plc.cerrar()
