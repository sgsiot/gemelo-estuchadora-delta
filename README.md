# Estuchadora delta — gemelo digital (TIA Portal V20 + WinCC Unified)

Reproduce la máquina del vídeo: los estuches de chocolate llegan sueltos por la cinta superior, con posición y giro variables. Una cámara los localiza y un robot delta con cabezal de 4 ventosas los coge al vuelo, los gira 90° y los deja en cajas de cartón con separadores. Las cajas están en la cinta de rodillos delantera, que avanza a impulsos.

Con la configuración por defecto (cinta a 200 mm/s) hace unos **44–47 estuches/min**, el ritmo del vídeo, sin pérdidas. El techo del robot está en unos 65/min.

![HMI en runtime (WinCC Unified PC RT + PLCSIM)](docs/img/01_tia_runtime_hmi.png)

| Escena 3D (vista "vídeo") | Escena 3D (vista general) |
|---|---|
| ![](docs/img/05_escena3d_vista_video.png) | ![](docs/img/06_escena3d_vista_general.png) |

```
 cinta + encoder ──► FC_Camara (dispara cada 240 mm, latchea el encoder) ──► DB300 DB_VisionIF
        ▲                     │  FuenteVision = 0: el PLC hace de cámara                ▲
        │                     └─ FuenteVision = 1: vuestra app Python/Flask (Snap7) ────┘
        │                                                                   │
        │          FC_Seguimiento: cola de 16 con conveyor tracking y filtro de duplicados
        │                                                                   ▼
  FC_Cinta ◄── FC_Maquina (modos, alarmas, KPIs) ──► FC_Robot: interceptación, trayectoria "gate",
  FC_Cajas                                           cinemática inversa delta, vacío/soplado
                                                                            │
           FC_Empaquetar ─► DB_Hmi.TwinState (WString) ─► tag Est_TwinState ─► control 3D (three.js)
```

## Contenido

| Carpeta | Qué hay |
|---|---|
| `PLC/` | Fuentes externas SCL en orden: `01_Tipos.udt`, `02_Datos.db`, `03_Funciones.scl`, `04_Simulacion.scl`, `05_Control.scl`, `06_Empaquetado.scl`, `07_Main.scl` (OB1) |
| `hmi_openness/` | Generador C# (Openness V20): importa las fuentes, fija DB300, compila, crea 136 tags y las pantallas `Est_Principal` y `Est_Vision` |
| `CWC/` | Custom Web Control 3D `{E063F198-621A-40E4-B34C-43A7E0F962B6}`, su `.zip` y `build_cwc.py` |
| `python/` | `plc_vision_bridge.py` (Snap7 ↔ DB300) y `flask_vision_blueprint.py` para vuestra app |
| `preview/index.html` | Vista previa autónoma: el mismo control 3D movido por el emulador, con mandos y fallos. Se abre en cualquier navegador |
| `pruebas/` | `twin.js` (emulador), `scl2js.py` (traduce las fuentes SCL reales a JS) y `comparar.js` (las ejecuta contra el emulador) |

## Capturas

| | |
|---|---|
| ![Control 3D en el editor de pantallas](docs/img/02_tia_editor_control3d.png) | ![Mis controles](docs/img/03_tia_mis_controles.png) |
| Control 3D colocado en `Est_Principal` | El Custom Web Control en *Mis controles* |
| ![Tabla de tags](docs/img/04_tia_tabla_tags.png) | ![Pantalla de visión](docs/img/08_pantalla_vision_render.png) |
| Tabla `Estuchadora` (136 tags) creada por el generador | Pantalla `Est_Vision`: imagen de cámara, cola de seguimiento, parámetros y fallos |

`preview/index.html` funciona sin TIA en cualquier navegador:

![Vista previa en navegador](docs/img/07_vista_previa_navegador.png)

## Puesta en marcha

1. **Proyecto TIA V20**: una CPU S7-1500 (PLCSIM) y un **WinCC Unified PC RT** con la conexión HMI a la CPU. Las pantallas son de 1920×1080; un panel tipo MTP1200 (1280×800) no las admite.
2. **Control 3D**: copia `webcc.min.js` del ejemplo oficial de Siemens de Custom Web Controls ([SIOS 109779176](https://support.industry.siemens.com/cs/ww/en/view/109779176), vale el *Gauge Custom Web Control*) a `CWC/{E063F198-…}/control/js/` y ejecuta `python CWC/build_cwc.py`. Copia el `.zip` que sale a `<proyecto>\UserFiles\CustomControls` y vuelve a abrir el proyecto. Sin `webcc.min.js` el control funciona igual, pero arranca en **DEMO** con su propia simulación y no lee el PLC.
3. **Generador** (con el proyecto abierto en TIA):
   ```
   cd hmi_openness
   dotnet build -c Release
   bin\Release\net48\EstuchadoraHmi.exe --plc PLC_1 --hmi HMI_RT_1 --conexion HMI_Connection_1
   ```
   - `--solo-hmi` no reimporta el PLC. `--sin-compilar` no compila.
   - `--dump Est_Principal` vuelca las propiedades de los elementos sin tocar nada (para diagnosticar).
   - Si TIA está en otra ruta: `-p:TiaApi="D:\…\PublicAPI\V20"` al compilar y la variable `TIA_PUBLICAPI` al ejecutar.
   - Al final imprime los **pasos manuales pendientes**: lo que la API no deja hacer.
4. **Control 3D (a mano)**: Openness V20 no permite elegir el tipo de un Custom Web Control, así que el generador deja un texto en su sitio. Arrastra *Estuchadora delta 3D* desde *Mis controles* a `Est_Principal` (X 12, Y 90, 1376×978) y en *Propiedades* enlaza `TwinState` ← tag `Est_TwinState` (100 ms) y `CameraView` ← `Est_Vista`. Si relanzas el generador, el control se conserva.
5. Pantalla inicial: *Runtime settings* → *General* → `Est_Principal`. Compila el HMI (*Software, compilar todo*).

   **Sin generador**: en Fuentes externas añade las 7 fuentes en orden → *Generar bloques*. Pon `DB_VisionIF` = DB300 (sin numeración automática) y compila.
6. Carga la CPU en PLCSIM, arranca la simulación del HMI y pulsa **Marcha**.

El gemelo mide su propio tiempo de ciclo con `RUNTIME`, así que funciona igual desde OB1. Si quieres un movimiento más regular, crea un OB30 de 4 ms y mueve las dos llamadas de `Main` a ese OB.

## Lógica (lo importante)

- **Seguimiento de cinta**: `X(t) = CamX + Det.X + (Enc − EncDisparo)`. `EncDisparo` es el encoder latcheado en el disparo `ResTrigId` (`TrigRing[TrigId mod 16]`), así que la latencia de la visión (80 ms, 400 ms…) no afecta a la precisión.
- **Duplicados**: el campo de visión (480 mm) es mayor que el paso de disparo (240 mm), así que casi todos los estuches salen en dos imágenes. Se filtran comparando con la posición actual de los que ya están en la cola (`TolDuplicado` 25 mm).
- **Interceptación**: elige el estuche más adelantado que se puede alcanzar e itera *duración del movimiento ↔ avance de la cinta*. Si el estuche aún no está en la ventana de cogida, alarga el movimiento para llegar justo cuando entra.
- **Trayectoria "gate"** (`FC_SegEval`): salida y llegada verticales. La X llega con la velocidad de la cinta, el robot acompaña al estuche 60 ms mientras hace vacío y sale con esa misma velocidad, sin saltos. El 4.º eje corrige el giro detectado al coger y deja el estuche a 90° en la caja.
- **Cinemática inversa delta** (`FC_DeltaIK`): R = 210, r = 60, brazo = 400, antebrazo = 950, base a Z = 1050, herramienta = 140 mm. Comprobada contra la directa (error < 1e-12 mm). En la zona de trabajo los ejes van de −42° a 70°.
- **Cajas**: 3 compartimentos × 5 capas = 15 estuches. Cuando una caja se llena, la cinta avanza 520 mm. El robot no deja nada mientras la cinta indexa: espera encima con el estuche cogido. Sin cajas en el almacén salta la alarma 5 y **se para la cinta de entrada**, así no se pierde producto.
- **Modos**: Marcha / Paro (termina el ciclo; la cinta solo sigue mientras el robot va a coger) / Rearme. Seta y puerta paran los ejes donde estén.
- **Alarmas**: 1 seta, 2 puerta, 3 fuera de alcance, 4 tres fallos de vacío seguidos, 5 sin cajas, 6 la visión no responde (1,5 s), 7 aviso de eficiencia < 90 %.

## Pruebas hechas aquí

- **Las fuentes SCL reales**, traducidas a JS con `pruebas/scl2js.py` y ejecutadas a 4 ms, comparadas con el emulador:

| Escenario | SCL: cogidos / perdidos | Resultado |
|---|---|---|
| Normal, 180 s | 131 / 0 | 47/min, 7 cajas |
| Cinta a 260 mm/s | 166 / 0 | 56/min |
| 5 % no detectados + 3 % sin vacío | 126 / 4 | sigue produciendo |
| Visión con 300 ms de latencia | 130 / 0 | igual que con 80 ms |
| Almacén con 3 cajas | 45 / 0 | alarma 5 y entrada parada |
| Seta a los 30 s, rearme y marcha | 34 / 0 | reanuda bien |
| 100 % sin vacío | 0 / 0 | alarma 4 al tercer fallo, máquina en FALLO |

- **Generador C#**: compila contra un modelo de la API Openness. Lo he ejecutado dos veces seguidas (la segunda reutiliza los 136 tags) y he pintado las pantallas resultantes con los valores reales del PLC simulado.
- **Control 3D**: probado en Chromium en las cuatro vistas.
- **Protocolo Python**: probado contra un PLC simulado en memoria.

**Probado en TIA Portal V20**: las fuentes generan y compilan, el PLC corre en PLCSIM y el HMI arranca en WinCC Unified PC RT (ver captura). El control 3D se coloca y enlaza a mano (paso 4).

## Visión real (vuestra app Python/Flask)

1. PLCSIM Advanced o CPU real, con PUT/GET permitido. DB300 ya es de acceso estándar.
2. En el HMI pon `Vision (0 PLC, 1 externa)` = 1.
3. `python python/plc_vision_bridge.py <ip>` publica detecciones de prueba. En vuestra app usa `VisionPlc.publicar(objetos, trig_id)` o el blueprint `/vision/plc/resultado`.
4. Coordenadas: mm desde el centro de la imagen, X en el sentido de la cinta, Y hacia el operario, giro en grados. El centro de la imagen está en `CamX` (−1000 mm del eje del robot).
