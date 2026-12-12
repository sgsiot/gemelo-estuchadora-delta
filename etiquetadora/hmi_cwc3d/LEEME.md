# Vista 3D de la etiquetadora (Custom Web Control para WinCC Unified)

Vista 3D con Three.js (r128) que se incrusta en la pantalla **Etiquetadora** como control web personalizado. Se mueve con los mismos tags que el HMI 2D.

## Contenido

```
hmi_cwc3d/
├─ manifest.json          propiedades del control (Enc, Vel, Estado, Fallo, DiamA...)
├─ LEEME.md               este archivo
├─ assets/                (vacia) aqui va el icono del control, ver paso 1
└─ control/
   ├─ index.html          pagina del control (carga Three.js, WebCC y la escena)
   └─ js/
      ├─ three.min.js     Three.js r128 (incluido)
      ├─ etiq3d.js        escena: cinta, garrafas con etiqueta, cabezales A y B, bobinas, panel, baliza
      └─ webcc.min.js     FALTA: ver paso 1
```

## 1. Preparar el paquete (pendiente, hecho a medias)

1. **`webcc.min.js`** no va incluido. Es la libreria de enlace de Siemens que viene con el ejemplo "Integrating user-defined controls into WinCC Unified (Custom Web Controls)" (documento 109779176). Copiala en `control/js/`. Sin ella el control funciona en modo DEMO, pero no lee los tags.
2. **Icono**: pon una imagen PNG pequena en `assets/` y referenciala en `manifest.json` como indica el ejemplo de Siemens.
3. **Empaquetado**: comprime *solo* las carpetas `assets` y `control` y el `manifest.json` (no la carpeta padre), y renombra el zip al GUID del manifest entre llaves, p. ej. `{008E12F1-DE30-4430-BC79-4F4238417119}.zip`.
4. **Instalacion**: en `...\Project_1\UserFiles\CustomControls\` (solo este proyecto) o en `C:\Program Files\Siemens\Automation\Portal V20\Data\Hmi\CustomControls\` (todos los proyectos).

> El `manifest.json` lo he escrito siguiendo la estructura que describe el ejemplo de Siemens (propiedades, metodos, eventos). **No lo he validado contra TIA V20.** Compara los nombres y tipos con el manifest del ejemplo antes de instalarlo.

## 2. Colocarlo en la pantalla

1. Abre la pantalla **Etiquetadora** (o una copia) en un proyecto de **PC Runtime**. Los paneles no son adecuados para 3D (la documentacion de Siemens lo desaconseja).
2. Arrastra **Etiquetadora3D** desde *Herramientas > Mis controles* hasta el area de la pantalla, a pantalla completa (1920 × 1080 o el area que quieras).
3. En *Interfaz*, enlaza cada propiedad a su tag (tipo *Tag*, sin "solo lectura" para las que el control no escribe):

| Propiedad | Tag del HMI | Notas |
|---|---|---|
| Enc | `S_Enc` | DInt, 0.1 mm |
| Vel | `E_VelMedida` | m/min |
| Estado | `E_Estado` | 0 parada, 1 marcha, 3 manual, 4 fallo, 5 salida llena |
| Fallo | `E_HayFallo` | Bool |
| DiamA / DiamB | `S_A_Diam` / `S_B_Diam` | mm |
| DiamRebA / DiamRebB | `S_A_DiamReb` / `S_B_DiamReb` | mm |
| AngA / AngB | `S_A_Ang` / `S_B_Ang` | grados |
| AngRebA / AngRebB | `S_A_AngReb` / `S_B_AngReb` | grados |

## 3. Probar

- **En TIA**: el editor puede mostrar el control en blanco o mal. Es normal. Para comprobar la escena, abre `control/index.html` en Chrome: se ve en modo DEMO.
- **En Runtime**: ejecuta la simulacion (PLCSIM) y pulsa Marcha. Si no ves datos, abre la pagina en Chrome con F12 para leer la consola.

## Lo que muestra

- Cinta con listones que avanzan con `S_Enc` (la posicion de la banda, como en el PLC).
- Garrafas de 5 L con tapon azul. Las etiquetas *C&C WINTER SCREENWASH −10 °C* aparecen al pasar por cada cabezal (A en el lado del operario, B en el opuesto).
- Bobinas de desenrollado y rebobinado que giran y cambian de tamaño con `S_*_Diam` y `S_*_Ang`.
- Pala de despegue, cepillo, panel tactil y baliza (rojo fallo, ambar espera/manual, verde marcha).
- Arrastrar con el raton para girar y rueda para acercar.

## Limitaciones conocidas

- **No hay una garrafa por producto**: las garrafas se colocan con la posicion de la cinta, no con `P01_X`…`P16_X`. El HMI 2D muestra el estado real de cada hueco; el 3D lo ilustra.
- **Las etiquetas** se muestran al pasar la garrafa por cada cabezal, no segun `EtqOff`/`EtqLen` de cada garrafa.
- **Sin tags reales** el control muestra DEMO, no datos de la planta.
- **Probado** solo en Chromium headless con la pagina sola (modo DEMO): sin errores de escena. **No probado** con `webcc.min.js`, ni en Unified PC Runtime, ni con el manifest.
