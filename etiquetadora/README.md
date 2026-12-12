# Gemelo digital · Etiquetadora a doble cara (TIA Portal V20 + WinCC Unified)

Réplica de la máquina del vídeo: una **etiquetadora de dos caras para garrafas de 5 L**. Las garrafas son blancas con tapón azul y avanzan por una cinta de inox con guías verdes. El **cabezal A** está en el lado del operario: dos columnas con collarines negros, banda vertical de etiquetas, pala de despegue y cepillo negro. El **cabezal B** está en el lado opuesto, un poco antes en la cinta. A la derecha hay un panel táctil sobre caja de inox y una baliza.

- **PLC (`PLC/`)**: 7 fuentes SCL en ANSI. Contienen el **modelo físico** (`FB_SimEtiquetadora`) y el **control** (`FB_Etiquetadora` + 2 × `FB_Cabezal`).
- **HMI (`hmi_openness/`)**: programa C# que, con TIA abierto, crea **240 tags** y las pantallas Unified **Etiquetadora** y **Etq_Ajustes** a 1920×1080.
- **Bocetos (`preview/`)**: las pantallas dibujadas con el propio generador, a partir de estados reales de la simulación.

El control (`FB_Etiquetadora`) **solo usa `DB_IO`, `DB_Mando` y `DB_Param`**, igual que con la máquina real. Para llevarlo a una máquina de verdad basta con cablear `DB_IO` a la periferia y quitar la llamada a `DB_SimEtiquetadora`.

## Carpetas

```
GemeloEtiquetadora/
├─ PLC/                          fuentes externas (ANSI) — importar en este orden
│  01_Tipos.udt                  typeProducto, typeCabezal, typeFormato
│  02_Datos.db                   DB_IO (E/S), DB_Mando (HMI), DB_Param (formato, geometría, recetas)
│  03_Funciones.scl              FC_Aleatorio, FC_Cubre
│  04_FB_SimEtiquetadora.scl     modelo físico: cinta, garrafas, bobinas, banda, sensores
│  05_FB_Etiquetadora.scl        FB_Cabezal (x2) + FB_Etiquetadora (modos, fallos, contadores, formatos)
│  06_DB_Instancias.db           DB_SimEtiquetadora, DB_Etiquetadora
│  07_Main.scl                   OB1: llama a la simulación y al control
├─ hmi_openness/                 generador C# del HMI Unified (EtiquetadoraHmi.exe)
└─ preview/                      bocetos de las pantallas
```

## 1. PLC (S7-1500 + PLCSIM)

**Opción A — automática (recomendada).** Con TIA abierto, el proyecto cargado y **sin conexión online**:
```
cd ...\GemeloEtiquetadora\hmi_openness
dotnet build -c Release
bin\Release\net48\EtiquetadoraHmi.exe --conexion "HMI_Connection_1"
```
El generador importa las 7 fuentes, genera los bloques, compila el PLC y después crea el HMI.

**Opción B — a mano.**
1. En *Fuentes externas → Agregar archivo*, añade los 7 archivos de `PLC`.
2. Haz *Generar bloques a partir de la fuente* en orden, de 01 a 07.
3. Compila el PLC (reconstruir todo).
4. Lanza el generador con `--solo-hmi`.

> `07_Main.scl` **sustituye el Main** del proyecto. Si tu Main ya tiene otras cosas, no importes esa fuente y pon en tu Main: `"DB_SimEtiquetadora"();` y `"DB_Etiquetadora"();`

Si no encuentra `Siemens.Engineering.dll`: `dotnet build -c Release -p:TiaPublicApi="carpeta donde está la dll"`.

**Prueba sin HMI** con una tabla de observación:
- Pon `"DB_Mando".Marcha` a 1. El PLC la devuelve a 0.
- `"DB_SimEtiquetadora".Num` debe ir subiendo (garrafas en la cinta).
- `"DB_Etiquetadora".EtqA` y `.EtqB` cuentan etiquetas.
- `.Producidas` cuenta las garrafas que salen.

## 2. HMI Unified (1920 × 1080)

1. Necesitas un **WinCC Unified PC RT** (o un panel Unified de 1920×1080) conectado a la CPU, con la conexión HMI creada (`HMI_Connection_1`).
2. Ejecuta el generador. Con `--solo-hmi` solo toca el HMI.
3. Antes de crear los tags, el generador comprueba que los 5 DB del gemelo existen. Si alguno está sin compilar, compila el PLC.
4. Al final:
   1. **HMI_RT_1 → Compilar → Software (reconstruir todo)**.
   2. Carga el PLC en PLCSIM.
   3. Pulsa **Iniciar simulación**.

Se puede relanzar las veces que haga falta. Los tags se **reutilizan** por nombre (así no aparece el error "name exists" del Runtime). Los que sobran de la tabla `Etiquetadora` se borran. Las dos pantallas se recrean.

Las bobinas se dibujan con `HmiCircle`. La primera vez el generador deja un `propiedades_HmiCircle.txt` junto al exe. Si TIA no acepta alguna propiedad del círculo, el aviso sale en amarillo en la consola: pásamelo y lo ajusto. Si tu versión no tuviera `HmiCircle`, las bobinas salen cuadradas pero todo lo demás funciona.

## 3. Pantallas

**Etiquetadora**
- **Planta.**
  - Se ven las dos bobinas de etiquetas, que **giran y menguan**, y los rebobinadores del soporte, que **crecen**.
  - La banda recorre los rodillos y el bailarín. El motor paso a paso se pone en verde cuando tira.
  - Están la horquilla de hueco, la pala, el cepillo, las fotocélulas de producto (con su haz rojo) y los sensores de verificación.
  - Las tablillas de la cadena avanzan con el encoder.
  - Cada garrafa lleva su etiqueta A abajo y la B arriba, que crecen mientras se pegan.
- **Alzado desde el lado del operario**, como la cámara del vídeo.
  - Garrafas con asa y tapón azul. Las etiquetas *-10 °C* avanzan por la banda amarillenta hasta la pala y se pegan en la garrafa mientras pasa.
  - Guía verde con postes y pomos negros, columnas del cabezal A en primer plano y cabezal B al fondo.
  - Panel táctil con la baliza (verde, ámbar y roja de verdad).
  - Si una etiqueta no pega, se ve **colgando de la pala**.
- **A la derecha:** estado de cada cabezal (sensores, bobina, etiquetas, sin etiqueta, caídas, cola de disparos), producción, y los 9 fallos y 4 avisos.

**Etq_Ajustes**
- Mando manual: jog de la cinta, *sacar 1 etiqueta* por cada cabezal, habilitar cabezales, bobina nueva.
- Los 3 formatos: **garrafa 5 L / 10 L / 2 L**.
- 17 parámetros editables y diagnóstico (encoder, velocidades de banda, disparos perdidos…).
- **Inyección de fallos:** romper banda A/B, % de etiquetas que no pegan, atascar una garrafa en la entrada, máquina siguiente llena, disparo del variador y "bobina casi vacía".

## 4. Cómo trabaja el control

1. La **fotocélula** de cada cabezal ve el frontal de la garrafa y guarda en una cola la **cota de encoder** del disparo: distancia fotocélula–pala más posición de la etiqueta. El encoder es de 0,1 mm.
2. Al llegar a esa cota, la banda sale **engranada al encoder de la cinta** (+ ajuste %) hasta que la **horquilla** ve el hueco. El sensor está calibrado para que, al parar, la siguiente etiqueta quede con el borde en la punta de la pala.
3. Si la cinta para (paro, seta, salida llena), la banda para con ella. La etiqueta a medias **termina sola al volver a arrancar**.
4. El **sensor de verificación**, después del cepillo, mira cada garrafa en el centro de su etiqueta. Si falta y está activado *Parar si falta etiqueta*, salta un fallo.
5. Si la banda recorre **más de 1,6 pasos de etiqueta sin ver hueco**, salta *banda rota*. Si ve **hueco continuo**, salta *bobina agotada*.
6. Las garrafas que ya estaban en cola cuando salta un fallo de cabezal se cuentan como faltas, pero no vuelven a parar la máquina.

## 5. Validación

Antes de entregarlo, la lógica del PLC se ha probado con una copia fiel en Python, en 11 escenarios:
- Ciclo normal y paro/rearranque.
- Salida bloqueada.
- Despegue del 30 %, rotura de banda, bobina agotada y atasco en la entrada.
- Seta y variador.
- Cambio a 10 L y a 2 L.
- Velocidad ×5 con ajuste +3 %.
- Avance manual.

**Precisión de la etiqueta a ×1: ±0,5 mm** sobre la posición pedida, en los tres formatos. El generador se ha compilado y ejecutado contra unos stubs de la API Openness, que es de donde salen los bocetos.

> No lo he podido ejecutar contra un TIA V20 real. Si alguna propiedad de Unified no la acepta, el generador no se para: la apunta en amarillo y sigue. Pásame esas líneas y lo corrijo.
