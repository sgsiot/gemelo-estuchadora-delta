using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;

namespace EstuchadoraHmi
{
    /// Tags y pantallas WinCC Unified de la estuchadora delta.
    internal class Estuchadora
    {
        public const string PantPrincipal = "Est_Principal";
        public const string PantVision = "Est_Vision";
        public const string Tabla = "Estuchadora";
        public const string CwcGuid = "E063F198-621A-40E4-B34C-43A7E0F962B6";

        readonly object _hmi;
        readonly string _conexion;
        public Estuchadora(object hmi, string conexion) { _hmi = hmi; _conexion = conexion; }

        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }
        static Color C(uint argb) { return Color.FromArgb(unchecked((int)argb)); }

        // tema claro
        static readonly Color Fondo = C(0xFFEEF2F4), Panel = C(0xFFFFFFFF), PanelSuave = C(0xFFF5F7F8), Borde = C(0xFFCFD8DC),
            Texto = C(0xFF1E2A33), TextoSuave = C(0xFF607D8B), Acento = C(0xFF0288D1), Verde = C(0xFF2E7D32),
            Rojo = C(0xFFC62828), Ambar = C(0xFFF9A825), Boton = C(0xFFDCE3EA), Blanco = C(0xFFFFFFFF), Cinta = C(0xFF37474F),
            Carton = C(0xFFB8875A);

        // ================================================================= TAGS
        readonly List<string[]> _tags = new List<string[]>();     // nombre, plc, tipo, rapido(1/0)
        void Tag(string nombre, string plc, string tipo, bool rapido = false) { _tags.Add(new[] { nombre, plc, tipo, rapido ? "1" : "0" }); }

        public static readonly (string tag, string plc, string tipo, string texto, string unidad, string fmt)[] Parametros =
        {
            ("Par_VelCinta", "VelCinta", "Real", "Velocidad cinta", "mm/s", "{F1}"),
            ("Par_Override", "Override", "Real", "Override robot", "%", "{F1}"),
            ("Par_VelSim", "VelSim", "Real", "Velocidad simulacion", "%", "{F1}"),
            ("Par_PasoMin", "PasoMin", "Real", "Paso estuches min", "mm", "{F1}"),
            ("Par_PasoMax", "PasoMax", "Real", "Paso estuches max", "mm", "{F1}"),
            ("Par_DispY", "DispY", "Real", "Dispersion lateral", "mm", "{F1}"),
            ("Par_DispRot", "DispRot", "Real", "Dispersion giro", "grados", "{F1}"),
            ("Par_PasoDisparo", "PasoDisparo", "Real", "Paso de disparo", "mm", "{F1}"),
            ("Par_LatenciaMs", "LatenciaMs", "Real", "Latencia vision", "ms", "{F1}"),
            ("Par_RuidoCam", "RuidoCam", "Real", "Ruido de medida", "mm", "{F1}"),
            ("Par_TolDuplicado", "TolDuplicado", "Real", "Tolerancia duplicados", "mm", "{F1}"),
            ("Par_VentanaMin", "VentanaMin", "Real", "Ventana de cogida desde", "mm", "{F1}"),
            ("Par_VentanaMax", "VentanaMax", "Real", "Ventana de cogida hasta", "mm", "{F1}"),
            ("Par_VelMedia", "VelMedia", "Real", "Velocidad media delta", "mm/s", "{F1}"),
            ("Par_PermanenciaMs", "PermanenciaMs", "Real", "Acompanamiento + vacio", "ms", "{F1}"),
            ("Par_Columnas", "Columnas", "Int", "Compartimentos por caja", "", null),
            ("Par_Capas", "Capas", "Int", "Capas por compartimento", "", null),
            ("Par_CajasAlmacen", "CajasAlmacen", "Int", "Cajas al reponer", "", null),
            ("Par_FuenteVision", "FuenteVision", "Int", "Vision (0 PLC, 1 externa)", "", null),
            ("Par_PctNoDetecta", "PctNoDetecta", "Real", "FALLO: no detectados", "%", "{F1}"),
            ("Par_PctFalloVacio", "PctFalloVacio", "Real", "FALLO: sin vacio", "%", "{F1}"),
        };

        static readonly string[] TextoAlarma =
        {
            "", "Seta de emergencia pulsada", "Puerta de proteccion abierta", "Posicion fuera de alcance del delta",
            "3 fallos de vacio seguidos", "Sin cajas: la entrada se ha parado", "La vision no responde",
            "Perdidas altas (eficiencia < 90 %)", "",
        };

        public void CrearTags()
        {
            foreach (var c in new[] { "Marcha", "Paro", "Rearme", "Reponer", "ResetKpi", "Seta", "Puerta", "Vacio", "HayFallo" })
                Tag("Est_" + c, "DB_Hmi." + c, "Bool", true);
            Tag("Est_Estado", "DB_Hmi.Estado", "Int", true);
            Tag("Est_EstadoRobot", "DB_Hmi.EstadoRobot", "Int", true);
            Tag("Est_Vista", "DB_Hmi.Vista", "Int", true);
            for (int i = 1; i <= 7; i++) Tag("Est_Alarma" + i, "DB_Hmi.Alarma[" + i + "]", "Bool", true);
            foreach (var k in new[] { "Cogidos", "Perdidos", "FalloVacio", "CogidaVacia", "CajasHechas", "FueraVentana", "Duplicados" })
                Tag("Est_" + k, "DB_Hmi.Kpi." + k, "DInt");
            Tag("Est_Ppm", "DB_Hmi.Kpi.Ppm", "Int");
            Tag("Est_Eficiencia", "DB_Hmi.Kpi.Eficiencia", "Real");
            Tag("Est_CicloMs", "DB_Hmi.Kpi.CicloMs", "Real");
            foreach (var k in new[] { "Almacen", "CajaN", "CajaCap", "Cola", "DetCnt" }) Tag("Est_" + k, "DB_Hmi." + k, "Int", true);
            Tag("Est_Disparos", "DB_Hmi.Disparos", "DInt", true);
            string[] tcp = { "X", "Y", "Z", "Giro" };
            for (int i = 0; i < 4; i++) Tag("Est_Tcp" + tcp[i], "DB_Hmi.Tcp[" + i + "]", "Real", true);
            for (int i = 1; i <= 3; i++) Tag("Est_Eje" + i, "DB_Hmi.Eje[" + i + "]", "Real", true);
            for (int i = 0; i < 8; i++)
            {
                Tag("Est_DetX" + i, "DB_Hmi.Det[" + i + "].X", "Real", true);
                Tag("Est_DetY" + i, "DB_Hmi.Det[" + i + "].Y", "Real", true);
                Tag("Est_DetRot" + i, "DB_Hmi.Det[" + i + "].Rot", "Real", true);
            }
            for (int i = 0; i < 16; i++)
            {
                Tag("Est_TrkX" + i, "DB_Hmi.TrkX[" + i + "]", "Real", true);
                Tag("Est_TrkY" + i, "DB_Hmi.TrkY[" + i + "]", "Real", true);
                Tag("Est_TrkSt" + i, "DB_Hmi.TrkSt[" + i + "]", "Int", true);
            }
            Tag("Est_TwinState", "DB_Hmi.TwinState", "WString", true);
            foreach (var p in Parametros) Tag(p.tag, "DB_Par." + p.plc, p.tipo);

            Console.WriteLine("Creando " + _tags.Count + " tags HMI en la tabla " + Tabla + "...");
            var tablas = Ui.Prop(_hmi, "TagTables");
            var tabla = Ui.Buscar(tablas, Tabla) ?? Ui.Crear2(tablas, Tabla);
            var tags = Ui.Prop(_hmi, "Tags");
            int nuevos = 0, reutilizados = 0;
            var queridos = new HashSet<string>(_tags.Select(x => x[0]));
            foreach (var d in _tags)
            {
                var t = Ui.Buscar(tags, d[0]);
                if (t == null) { t = CrearTag(tags, d[0]); nuevos++; } else reutilizados++;
                Ui.SetSilencioso(t, Tabla, "TagTable");
                Ui.Set(t, "Connection", _conexion);
                PonerPlcTag(t, d[0], d[1]);
                Ui.SetSilencioso(t, d[3] == "1" ? "T100ms" : "T250ms", "AcquisitionCycle");
            }
            // quita de nuestra tabla los tags que ya no se usan
            int quitados = 0;
            var enTabla = Ui.Prop(tabla, "Tags") as IEnumerable;
            if (enTabla != null)
                foreach (var t in enTabla.Cast<object>().ToList())
                    if (!queridos.Contains(Ui.Prop(t, "Name") as string ?? ""))
                        try { t.GetType().GetMethod("Delete", Type.EmptyTypes).Invoke(t, null); quitados++; } catch { }
            Console.WriteLine("  tags: " + nuevos + " nuevos, " + reutilizados + " reutilizados, " + quitados + " quitados" +
                              (_sinPlc > 0 ? ", " + _sinPlc + " SIN VARIABLE DE PLC" : ""));
        }

        static object CrearTag(object tags, string nombre)
        {
            var creates = tags.GetType().GetMethods().Where(x => x.Name == "Create" && !x.IsGenericMethod).ToList();
            var m2 = creates.FirstOrDefault(x => x.GetParameters().Length == 2 && x.GetParameters().All(p => p.ParameterType == typeof(string)));
            if (m2 != null) return m2.Invoke(tags, new object[] { nombre, Tabla });
            return creates.First(x => x.GetParameters().Length == 1).Invoke(tags, new object[] { nombre });
        }

        int _sinPlc;
        /// PlcTag sin comillas (DB_Hmi.Estado); si TIA no lo acepta, con comillas ("DB_Hmi".Estado).
        void PonerPlcTag(object tag, string nombre, string plc)
        {
            var p = tag.GetType().GetProperty("PlcTag");
            if (p == null) { Ui.Set(tag, "PlcTag", plc); return; }
            int punto = plc.IndexOf('.');
            string conComillas = "\"" + plc.Substring(0, punto) + "\"" + plc.Substring(punto);
            Exception error = null;
            foreach (var ruta in new[] { plc, conComillas })
            {
                try { p.SetValue(tag, ruta); return; }
                catch (Exception ex) { error = Ui.Raiz(ex); }
            }
            _sinPlc++;
            if (_sinPlc <= 3) Ui.Aviso("Tag " + nombre + ": no encuentro " + plc + " en el PLC (" + (error == null ? "" : error.Message.Split('\n').Last().Trim()) + ")");
        }

        // ================================================================= PRIMITIVAS
        object _scr;
        int _id;
        string Id(string pref) { return pref + "_" + (++_id); }
        object Items { get { return Ui.Prop(_scr, "ScreenItems"); } }

        bool _hay3D;
        /// Si la pantalla existe, la vacia pero CONSERVA el control 3D puesto a mano (HmiCustomWebControl).
        object NuevaPantalla(string nombre)
        {
            var screens = Ui.Prop(_hmi, "Screens");
            var s = Ui.Buscar(screens, nombre);
            _hay3D = false;
            if (s != null)
            {
                var items = Ui.Prop(s, "ScreenItems") as IEnumerable;
                foreach (var it in items.Cast<object>().ToList())
                {
                    if (it.GetType().Name == "HmiCustomWebControl") { _hay3D = true; continue; }
                    try { it.GetType().GetMethod("Delete", Type.EmptyTypes).Invoke(it, null); } catch { }
                }
            }
            else s = Ui.Crear2(screens, nombre);
            Ui.Set(s, "Width", 1920);
            Ui.Set(s, "Height", 1080);
            Ui.Set(s, "BackColor", Fondo);
            _scr = s; _id = 0;
            return s;
        }

        object Geo(object it, double x, double y, double w, double h)
        {
            Ui.Set(it, "Left", (int)Math.Round(x)); Ui.Set(it, "Top", (int)Math.Round(y));
            Ui.Set(it, "Width", Math.Max(1, (int)Math.Round(w))); Ui.Set(it, "Height", Math.Max(1, (int)Math.Round(h)));
            return it;
        }

        object Rect(double x, double y, double w, double h, Color fondo, Color? borde = null, int grosor = 1)
        {
            var r = Geo(Ui.Crear(Items, "HmiRectangle", Id("Rect")), x, y, w, h);
            Ui.Set(r, "BackColor", fondo);
            Ui.Set(r, "BorderColor", borde ?? fondo);
            Ui.Set(r, "BorderWidth", borde == null ? 0 : grosor);
            return r;
        }

        object Txt(double x, double y, double w, double h, string texto, int tam = 14, Color? color = null, bool centro = false, bool negrita = false)
        {
            var t = Geo(Ui.Crear(Items, "HmiText", Id("Txt")), x, y, w, h);
            Ui.Texto(t, "Text", texto);
            Ui.Set(t, "ForeColor", color ?? Texto);
            var f = Ui.Prop(t, "Font");
            Ui.Set(f, "Size", tam);
            if (negrita) Ui.SetSilencioso(f, "Bold", "Weight");
            Ui.SetEnum(t, "HorizontalTextAlignment", centro ? "Center" : "Left");
            Ui.SetEnum(t, "VerticalTextAlignment", "Center", "Middle");
            return t;
        }

        /// formato solo para Real ("{F1}"); los enteros sin formato
        object Io(double x, double y, double w, double h, string tag, string formato = null, bool entrada = false,
                  int tam = 14, Color? color = null, bool derecha = true)
        {
            var io = Geo(Ui.Crear(Items, "HmiIOField", Id("IO")), x, y, w, h);
            Ui.TagDin(io, "ProcessValue", tag);
            Ui.Set(io, "IOFieldType", entrada ? "InputOutput" : "Output");
            if (formato != null) Ui.Set(io, "OutputFormat", formato);
            Ui.Set(io, "ForeColor", color ?? Texto);
            Ui.Set(io, "BackColor", entrada ? Blanco : Color.Transparent);
            Ui.Set(io, "BorderColor", entrada ? Acento : Color.Transparent);
            Ui.Set(io, "BorderWidth", entrada ? 1 : 0);
            Ui.Set(Ui.Prop(io, "Font"), "Size", tam);
            Ui.SetEnum(io, "HorizontalTextAlignment", derecha ? "Right" : "Left");
            return io;
        }

        static bool Claro(Color c) { return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 150; }

        object Btn(double x, double y, double w, double h, string texto, string script, Color fondo, int tam = 15)
        {
            var b = Geo(Ui.Crear(Items, "HmiButton", Id("Btn")), x, y, w, h);
            Ui.Texto(b, "Text", texto);
            Ui.Set(b, "BackColor", fondo);
            Ui.Set(b, "ForeColor", Claro(fondo) ? Texto : Color.White);
            Ui.Set(Ui.Prop(b, "Font"), "Size", tam);
            Ui.Evento(b, script);
            return b;
        }

        static void Din(object item, string prop, string js, params string[] tags) { Ui.ScriptDin(item, prop, js, tags); }
        static string Lee(string tag) { return "Tags(\"" + tag + "\").Read()"; }
        static string Pulso(string tag) { return "Tags(\"" + tag + "\").Write(true);"; }
        static string Conmuta(string tag) { return "Tags(\"" + tag + "\").Write(!Tags(\"" + tag + "\").Read());"; }
        static string Escribe(string tag, double v) { return "Tags(\"" + tag + "\").Write(" + N(v) + ");"; }
        static string Ir(string pantalla) { return "HMIRuntime.UI.SysFct.ChangeScreen(\"" + pantalla + "\", \".\");"; }

        object BtnConmuta(double x, double y, double w, double h, string texto, string tag, uint on, int tam = 14)
        {
            var b = Btn(x, y, w, h, texto, Conmuta(tag), Boton, tam);
            Din(b, "BackColor", "return " + Lee(tag) + " ? 0x" + on.ToString("X8") + " : 0xFFDCE3EA;", tag);
            Din(b, "ForeColor", "return " + Lee(tag) + " ? 0xFFFFFFFF : 0xFF1E2A33;", tag);
            return b;
        }

        void Led(double x, double y, string tag, uint on = 0xFF43A047, double tam = 14)
        {
            var l = Rect(x, y, tam, tam, C(0xFFCFD8DC), Borde);
            Din(l, "BackColor", "return " + Lee(tag) + " ? 0x" + on.ToString("X8") + " : 0xFFCFD8DC;", tag);
        }

        void Kpi(double x, double y, string etiqueta, string tag, string fmt, string unidad, Color? color = null)
        {
            Rect(x, y, 170, 60, PanelSuave, Borde);
            Txt(x + 8, y + 2, 156, 18, etiqueta, 11, TextoSuave);
            Io(x + 4, y + 20, unidad == null ? 158 : 104, 36, tag, fmt, false, 21, color ?? Texto, false);
            if (unidad != null) Txt(x + 110, y + 26, 58, 26, unidad, 12, TextoSuave);
        }

        void Titulo(double x, double y, double w, string texto)
        {
            Txt(x, y, w, 24, texto.ToUpperInvariant(), 12, TextoSuave, false, true);
            Rect(x, y + 25, w, 1, Borde);
        }

        void Cabecera(string subtitulo, string otraPantalla, string textoOtra)
        {
            Rect(0, 0, 1920, 78, Panel, Borde);
            Txt(16, 6, 520, 34, "ESTUCHADORA DELTA", 22, Texto, false, true);
            Txt(16, 42, 440, 24, subtitulo, 12, TextoSuave);
            var est = Rect(470, 20, 170, 36, C(0xFF78909C));
            Din(est, "BackColor", "var e = " + Lee("Est_Estado") + "; return [0xFF78909C, 0xFF2E7D32, 0xFFF9A825, 0xFFC62828, 0xFFB71C1C][e] || 0xFF78909C;", "Est_Estado");
            var et = Txt(470, 20, 170, 36, "PARADA", 15, Blanco, true, true);
            Din(et, "Text", "var e = " + Lee("Est_Estado") + "; return ['PARADA', 'EN MARCHA', 'PARANDO', 'FALLO', 'EMERGENCIA'][e] || '?';", "Est_Estado");
            double x = 660;
            Kpi(x, 9, "Estuches / min", "Est_Ppm", null, null, Acento); x += 178;
            Kpi(x, 9, "Cogidos", "Est_Cogidos", null, null); x += 178;
            Kpi(x, 9, "Perdidos", "Est_Perdidos", null, null, Rojo); x += 178;
            Kpi(x, 9, "Eficiencia", "Est_Eficiencia", "{F1}", "%", Verde); x += 178;
            Kpi(x, 9, "Cajas hechas", "Est_CajasHechas", null, null); x += 178;
            Kpi(x, 9, "Ciclo coger-dejar", "Est_CicloMs", "{F1}", "ms"); x += 178;
            Btn(1740, 16, 164, 46, textoOtra, Ir(otraPantalla), Acento, 15);
        }

        // ================================================================= PANTALLAS
        public void CrearPantallas()
        {
            Console.WriteLine("Creando pantalla " + PantPrincipal + "...");
            Principal();
            Console.WriteLine("Creando pantalla " + PantVision + "...");
            Vision();
            var rs = Ui.Prop(_hmi, "RuntimeSettings");
            var pant = Ui.Buscar(Ui.Prop(_hmi, "Screens"), PantPrincipal);
            if (rs == null || Ui.SetSilencioso(rs, pant, "StartScreen") == null)
                Ui.Pendiente("Pon " + PantPrincipal + " como pantalla inicial (Configuracion de runtime > General).");
        }

        void Principal()
        {
            NuevaPantalla(PantPrincipal);
            Cabecera("Gemelo digital · delta + vision + tracking", PantVision, "Vision y ajustes");

            // ---------------------------------------------- escena 3D (Custom Web Control)
            Rect(10, 88, 1380, 982, Panel, Borde);
            ControlWeb3D(12, 90, 1376, 978);

            // ---------------------------------------------- mando
            double X = 1402, W = 506;
            Rect(X, 88, W, 982, Panel, Borde);
            double x = X + 14, y = 96;
            Titulo(x, y, W - 28, "Mando"); y += 34;
            Btn(x, y, 150, 52, "Marcha", Pulso("Est_Marcha"), Verde, 17);
            Btn(x + 160, y, 150, 52, "Paro", Pulso("Est_Paro"), C(0xFF546E7A), 17);
            Btn(x + 320, y, 158, 52, "Rearme", Pulso("Est_Rearme"), Ambar, 17); y += 60;
            BtnConmuta(x, y, 150, 44, "Seta", "Est_Seta", 0xFFB71C1C);
            BtnConmuta(x + 160, y, 150, 44, "Puerta abierta", "Est_Puerta", 0xFFF57C00);
            Btn(x + 320, y, 158, 44, "Reponer cajas", Pulso("Est_Reponer"), Boton, 14); y += 54;

            Titulo(x, y, W - 28, "Vista 3D"); y += 32;
            string[] vistas = { "General", "Video", "Planta", "Camara" };
            for (int i = 0; i < 4; i++)
            {
                var b = Btn(x + i * 121, y, 113, 38, vistas[i], Escribe("Est_Vista", i), Boton, 13);
                Din(b, "BackColor", "return " + Lee("Est_Vista") + " == " + i + " ? 0xFF0288D1 : 0xFFDCE3EA;", "Est_Vista");
                Din(b, "ForeColor", "return " + Lee("Est_Vista") + " == " + i + " ? 0xFFFFFFFF : 0xFF1E2A33;", "Est_Vista");
            }
            y += 50;

            Titulo(x, y, W - 28, "Robot delta"); y += 32;
            var rs = Txt(x, y, 300, 26, "", 15, Texto, false, true);
            Din(rs, "Text", "var r = " + Lee("Est_EstadoRobot") + "; var t = {0: 'Libre, buscando estuche', 10: 'Yendo a coger', 20: 'Acompanando + vacio', " +
                "30: 'Llevando a la caja', 40: 'Soltando', 50: 'Esperando caja', 60: 'A reposo'}; return t[r] || ('Paso ' + r);", "Est_EstadoRobot");
            Led(x + 330, y + 6, "Est_Vacio", 0xFF00C853); Txt(x + 350, y, 120, 26, "Vacio", 13, TextoSuave);
            y += 34;
            string[] tcp = { "X", "Y", "Z", "Giro" };
            for (int i = 0; i < 4; i++)
            {
                Txt(x + i * 120, y, 60, 22, "TCP " + tcp[i], 11, TextoSuave);
                Io(x + i * 120, y + 20, 100, 28, "Est_Tcp" + tcp[i], "{F1}", false, 16);
            }
            y += 56;
            for (int i = 1; i <= 3; i++)
            {
                Txt(x + (i - 1) * 160, y, 150, 22, "Eje " + i + " (grados)", 11, TextoSuave);
                Io(x + (i - 1) * 160, y + 20, 120, 28, "Est_Eje" + i, "{F1}", false, 16);
                // barra de posicion del eje (-45 .. 100 grados)
                Rect(x + (i - 1) * 160, y + 52, 140, 8, PanelSuave, Borde);
                var bar = Rect(x + (i - 1) * 160, y + 52, 6, 8, Acento);
                Din(bar, "Left", "return " + N(x + (i - 1) * 160) + " + Math.round(134 * Math.min(1, Math.max(0, (" + Lee("Est_Eje" + i) + " + 45) / 145)));", "Est_Eje" + i);
            }
            y += 74;

            Titulo(x, y, W - 28, "Cajas"); y += 32;
            Txt(x, y, 150, 24, "Caja en llenado", 13, TextoSuave);
            Io(x + 150, y, 50, 24, "Est_CajaN", null, false, 16);
            Txt(x + 204, y, 20, 24, "/", 14, TextoSuave, true);
            Io(x + 222, y, 40, 24, "Est_CajaCap", null, false, 16, null, false);
            Txt(x + 290, y, 120, 24, "En almacen", 13, TextoSuave);
            Io(x + 400, y, 70, 24, "Est_Almacen", null, false, 16);
            y += 30;
            Rect(x, y, W - 28, 16, PanelSuave, Borde);
            var lleno = Rect(x, y, 2, 16, Carton);
            Din(lleno, "Width", "var c = " + Lee("Est_CajaCap") + "; return Math.max(2, Math.round(" + N(W - 28) + " * (c > 0 ? " + Lee("Est_CajaN") + " / c : 0)));", "Est_CajaN", "Est_CajaCap");
            y += 30;

            Titulo(x, y, W - 28, "Contadores"); y += 32;
            var cont = new[] { ("Fallos de vacio", "Est_FalloVacio"), ("Cogidas en vacio", "Est_CogidaVacia"), ("Fuera de ventana", "Est_FueraVentana"),
                               ("Duplicados filtrados", "Est_Duplicados"), ("Disparos de camara", "Est_Disparos"), ("En cola de seguimiento", "Est_Cola") };
            for (int i = 0; i < cont.Length; i++)
            {
                double cx = x + (i % 2) * 245, cy = y + (i / 2) * 30;
                Txt(cx, cy, 180, 26, cont[i].Item1, 12, TextoSuave);
                Io(cx + 180, cy, 55, 26, cont[i].Item2, null, false, 15);
            }
            y += 96;
            Btn(x + W - 28 - 160, y - 4, 160, 32, "Poner a cero", Pulso("Est_ResetKpi"), Boton, 12);
            y += 36;

            Titulo(x, y, W - 28, "Alarmas"); y += 32;
            for (int i = 1; i <= 7; i++)
            {
                uint col = i == 7 ? 0xFFF9A825u : (i == 5 ? 0xFFF57C00u : 0xFFC62828u);
                Led(x, y + 5, "Est_Alarma" + i, col);
                var t = Txt(x + 24, y, W - 60, 24, TextoAlarma[i], 13, TextoSuave);
                Din(t, "ForeColor", "return " + Lee("Est_Alarma" + i) + " ? 0x" + col.ToString("X8") + " : 0xFF90A4AE;", "Est_Alarma" + i);
                y += 27;
            }
        }

        void ControlWeb3D(double x, double y, double w, double h)
        {
            if (_hay3D) { Console.WriteLine("  control 3D existente: se conserva"); return; }
            object cwc = null;   // Openness no deja elegir el tipo del Custom Web Control: se pone a mano
            if (cwc == null)
            {
                Txt(x + 20, y + 20, w - 40, 60, "Aqui va el control 3D: arrastra 'Estuchadora delta 3D' desde Mis controles", 16, TextoSuave);
                Ui.Pendiente("Coloca el control 'Estuchadora delta 3D' (Mis controles) en " + PantPrincipal + " en X=" + x + " Y=" + y + " " + w + "x" + h + ".");
                Ui.Pendiente("Enlaza en el control: TwinState <- tag Est_TwinState (ciclo 100 ms) y CameraView <- Est_Vista.");
                return;
            }
            Geo(cwc, x, y, w, h);
            var tipoOk = Ui.SetSilencioso(cwc, "guid://" + CwcGuid, "ControlTypeId", "TypeId", "WebControlType", "Type")
                         ?? Ui.SetSilencioso(cwc, CwcGuid, "ControlTypeId", "TypeId", "WebControlType", "Type");
            if (tipoOk == null)
            {
                Ui.VolcarPropiedades(cwc);
                Ui.Pendiente("El control Est3D esta creado pero sin tipo: en sus propiedades elige 'Estuchadora delta 3D' (o borralo y arrastralo desde Mis controles). Mandame propiedades_" + cwc.GetType().Name + ".txt.");
            }
            bool a = Ui.TagDin(cwc, "TwinState", "Est_TwinState");
            bool b = Ui.TagDin(cwc, "CameraView", "Est_Vista");
            if (!a || !b) Ui.Pendiente("Enlaza en el control Est3D: TwinState <- tag Est_TwinState (ciclo 100 ms) y CameraView <- Est_Vista.");
        }

        // ------------------------------------------------------------------ pantalla de vision y ajustes
        // Imagen de la camara: 480 x 360 mm -> 1,2 px/mm
        const double KI = 1.2;
        // Cinta en planta: X -1500..900 mm -> 0,5 px/mm ; Y -430..-70 mm
        const double KB = 0.5, BX0 = -1500;

        void Vision()
        {
            NuevaPantalla(PantVision);
            Cabecera("Vision, seguimiento, parametros y fallos", PantPrincipal, "Maquina 3D");

            // ---------------------------------------------- imagen de la camara
            double px = 10, py = 88;
            Rect(px, py, 640, 620, Panel, Borde);
            Titulo(px + 14, py + 8, 612, "Ultima imagen de la camara (480 x 360 mm)");
            double ix = px + 32, iy = py + 50, iw = 480 * KI, ih = 360 * KI;
            Rect(ix, iy, iw, ih, Cinta, C(0xFF0288D1), 2);
            Rect(ix + iw / 2, iy, 1, ih, C(0xFF4FC3F7)); Rect(ix, iy + ih / 2, iw, 1, C(0xFF4FC3F7));
            for (int i = 0; i < 8; i++)
            {
                double w = 150 * KI, h = 100 * KI;
                var r = Rect(ix + iw / 2 - w / 2, iy + ih / 2 - h / 2, w, h, C(0xFFF5F3EE), C(0xFF00E676), 3);
                string lx = Lee("Est_DetX" + i), ly = Lee("Est_DetY" + i);
                Din(r, "Left", "return " + N(ix + iw / 2 - w / 2) + " + " + N(KI) + " * " + lx + ";", "Est_DetX" + i);
                Din(r, "Top", "return " + N(iy + ih / 2 - h / 2) + " + " + N(KI) + " * " + ly + ";", "Est_DetY" + i);
                Din(r, "Visible", "return " + Lee("Est_DetCnt") + " > " + i + ";", "Est_DetCnt");
                var t = Txt(ix + iw / 2 - 30, iy + ih / 2 - 12, 60, 24, (i + 1).ToString(), 16, C(0xFF1B5E20), true, true);
                Din(t, "Left", "return " + N(ix + iw / 2 - 30) + " + " + N(KI) + " * " + lx + ";", "Est_DetX" + i);
                Din(t, "Top", "return " + N(iy + ih / 2 - 12) + " + " + N(KI) + " * " + ly + ";", "Est_DetY" + i);
                Din(t, "Visible", "return " + Lee("Est_DetCnt") + " > " + i + ";", "Est_DetCnt");
            }
            // tabla de objetos
            double ty = iy + ih + 12;
            Txt(ix, ty, 60, 20, "Obj", 11, TextoSuave); Txt(ix + 60, ty, 100, 20, "X mm", 11, TextoSuave);
            Txt(ix + 160, ty, 100, 20, "Y mm", 11, TextoSuave); Txt(ix + 260, ty, 100, 20, "Giro", 11, TextoSuave);
            Txt(ix + 380, ty, 120, 20, "Objetos", 11, TextoSuave); Io(ix + 470, ty, 40, 20, "Est_DetCnt", null, false, 13);
            for (int i = 0; i < 4; i++)
            {
                double ry = ty + 20 + i * 22;
                Txt(ix, ry, 40, 20, (i + 1).ToString(), 12, TextoSuave);
                Io(ix + 40, ry, 90, 20, "Est_DetX" + i, "{F1}", false, 12);
                Io(ix + 140, ry, 90, 20, "Est_DetY" + i, "{F1}", false, 12);
                Io(ix + 240, ry, 90, 20, "Est_DetRot" + i, "{F1}", false, 12);
            }

            // ---------------------------------------------- seguimiento en planta
            double sx = 660, sy = 88, sw = 1250, sh = 300;
            Rect(sx, sy, sw, sh, Panel, Borde);
            Titulo(sx + 14, sy + 8, sw - 28, "Cola de seguimiento (planta de la cinta de entrada, encoder latcheado en cada disparo)");
            double bx = sx + 20, by = sy + 70, bw = 2400 * KB, bh = 360 * KB;
            Rect(bx, by, bw, bh, Cinta);
            // ventana de cogida
            var vmin = Rect(bx, by - 8, 2, bh + 16, Verde);
            Din(vmin, "Left", "return " + N(bx) + " + " + N(KB) + " * (" + Lee("Par_VentanaMin") + " - " + N(BX0) + ");", "Par_VentanaMin");
            var vmax = Rect(bx, by - 8, 2, bh + 16, Rojo);
            Din(vmax, "Left", "return " + N(bx) + " + " + N(KB) + " * (" + Lee("Par_VentanaMax") + " - " + N(BX0) + ");", "Par_VentanaMax");
            Txt(bx + KB * (-420 - BX0) - 60, by - 34, 140, 22, "ventana de cogida", 11, Verde);
            // campo de vision de la camara (X = -1000)
            Rect(bx + KB * (-1240 - BX0), by, 480 * KB, bh, C(0x330288D1), C(0xFF4FC3F7), 2);
            Txt(bx + KB * (-1240 - BX0), by - 26, 240, 22, "campo de la camara", 11, Acento);
            for (int i = 0; i < 16; i++)
            {
                var m = Rect(bx, by, 150 * KB, 100 * KB, C(0xFF4FC3F7), Blanco, 1);
                Din(m, "Left", "return " + N(bx - 75 * KB) + " + " + N(KB) + " * (" + Lee("Est_TrkX" + i) + " - " + N(BX0) + ");", "Est_TrkX" + i);
                Din(m, "Top", "return " + N(by - 50 * KB) + " + " + N(KB) + " * (" + Lee("Est_TrkY" + i) + " + 430);", "Est_TrkY" + i);
                Din(m, "Visible", "return " + Lee("Est_TrkSt" + i) + " > 0;", "Est_TrkSt" + i);
                Din(m, "BackColor", "return " + Lee("Est_TrkSt" + i) + " == 2 ? 0xFFFF9800 : 0xFF4FC3F7;", "Est_TrkSt" + i);
            }
            // TCP del robot cuando esta sobre la cinta
            var tcp = Rect(bx, by, 14, 14, C(0xFFE53935), Blanco, 2);
            Din(tcp, "Left", "return " + N(bx - 7) + " + " + N(KB) + " * (" + Lee("Est_TcpX") + " - " + N(BX0) + ");", "Est_TcpX");
            Din(tcp, "Top", "return " + N(by - 7) + " + " + N(KB) + " * (" + Lee("Est_TcpY") + " + 430);", "Est_TcpY");
            Din(tcp, "Visible", "return " + Lee("Est_TcpY") + " < -60;", "Est_TcpY");
            double ly2 = by + bh + 14;
            Rect(bx, ly2 + 4, 14, 14, C(0xFF4FC3F7)); Txt(bx + 20, ly2, 200, 22, "esperando", 12, TextoSuave);
            Rect(bx + 140, ly2 + 4, 14, 14, C(0xFFFF9800)); Txt(bx + 160, ly2, 200, 22, "asignado al robot", 12, TextoSuave);
            Rect(bx + 330, ly2 + 4, 14, 14, C(0xFFE53935)); Txt(bx + 350, ly2, 200, 22, "TCP del robot", 12, TextoSuave);
            Txt(bx + 520, ly2, 700, 22, "sentido de la cinta  >>>", 12, TextoSuave);

            // ---------------------------------------------- parametros
            double qx = 660, qy = 398, qw = 1250, qh = 672;
            Rect(qx, qy, qw, qh, Panel, Borde);
            Titulo(qx + 14, qy + 8, qw - 28, "Parametros (se escriben en DB_Par)");
            for (int i = 0; i < Parametros.Length; i++)
            {
                var p = Parametros[i];
                int col = i / 11, fila = i % 11;
                double cx = qx + 20 + col * 420, cy = qy + 48 + fila * 40;
                bool fallo = p.texto.StartsWith("FALLO");
                Txt(cx, cy, 230, 32, p.texto, 14, fallo ? Rojo : Texto);
                Io(cx + 236, cy + 2, 110, 30, p.tag, p.fmt, true, 15);
                Txt(cx + 352, cy, 60, 32, p.unidad, 12, TextoSuave);
            }
            // inyeccion rapida de fallos
            double fx = qx + 860, fy = qy + 48;
            Txt(fx, fy, 360, 28, "Escenarios rapidos", 15, Texto, false, true); fy += 36;
            Btn(fx, fy, 360, 42, "Produccion normal", Escribe("Par_PctNoDetecta", 0) + Escribe("Par_PctFalloVacio", 0) + Escribe("Par_LatenciaMs", 80) + Escribe("Par_VelCinta", 200), Verde); fy += 50;
            Btn(fx, fy, 360, 42, "Camara con 10 % de no detectados", Escribe("Par_PctNoDetecta", 10), Boton); fy += 50;
            Btn(fx, fy, 360, 42, "Ventosas gastadas (8 % sin vacio)", Escribe("Par_PctFalloVacio", 8), Boton); fy += 50;
            Btn(fx, fy, 360, 42, "Vision lenta (400 ms)", Escribe("Par_LatenciaMs", 400), Boton); fy += 50;
            Btn(fx, fy, 360, 42, "Cinta rapida (340 mm/s)", Escribe("Par_VelCinta", 340), Boton); fy += 50;
            Btn(fx, fy, 360, 42, "Camara lenta (simulacion al 25 %)", Escribe("Par_VelSim", 25), Boton); fy += 50;
            Btn(fx, fy, 360, 42, "Simulacion a tiempo real", Escribe("Par_VelSim", 100), Boton); fy += 64;
            Txt(fx, fy, 360, 22, "Vision = 1: el PLC deja de emular la camara", 12, TextoSuave);
            Txt(fx, fy + 22, 360, 22, "y espera los resultados de Python/Flask en DB300.", 12, TextoSuave);

            // ---------------------------------------------- interfaz con la vision (DB300)
            double ux = 10, uy = 718;
            Rect(ux, uy, 640, 352, Panel, Borde);
            Titulo(ux + 14, uy + 8, 612, "Interfaz de vision DB300 (DB_VisionIF, acceso estandar)");
            string[] filas =
            {
                "0   TrigId      DInt   PLC -> vision, +1 en cada disparo",
                "4   TrigEncCnt  DInt   encoder latcheado (0,05 mm/cuenta)",
                "8   Latido      DInt   PLC, +1 cada ciclo",
                "12  ResTrigId   DInt   vision -> PLC, disparo de la imagen",
                "16  ResSeq      DInt   vision -> PLC, +1 al publicar",
                "20  Cnt         Int    objetos (0..8)",
                "24  Obj[0..7]   X, Y, Rot, Score Real (16 bytes cada uno)",
            };
            for (int i = 0; i < filas.Length; i++) Txt(ux + 24, uy + 46 + i * 28, 600, 26, filas[i], 13, Texto);
            Txt(ux + 24, uy + 46 + 7 * 28 + 10, 200, 26, "Disparos", 13, TextoSuave);
            Io(ux + 140, uy + 46 + 7 * 28 + 10, 90, 26, "Est_Disparos", null, false, 15);
            Txt(ux + 260, uy + 46 + 7 * 28 + 10, 200, 26, "En cola", 13, TextoSuave);
            Io(ux + 340, uy + 46 + 7 * 28 + 10, 60, 26, "Est_Cola", null, false, 15);
            Txt(ux + 24, uy + 46 + 8 * 28 + 18, 600, 26, "X, Y en mm desde el centro de la imagen; X en el sentido de la cinta.", 12, TextoSuave);
        }
    }
}
