// Tags y pantallas WinCC Unified del gemelo de la etiquetadora a doble cara (replica del video)
// 1920 x 1080, tema claro.
//   Etiquetadora : maquina animada en PLANTA (bobinas que giran y menguan, banda, pala,
//                  cepillo, sensores) y en ALZADO desde el lado del operario, como la camara
//                  del video (garrafas con tapon azul, etiquetas avanzando por la banda y
//                  pegandose), estado de los dos cabezales, produccion y fallos
//   Etq_Ajustes  : mando manual, formatos, parametros, inyeccion de fallos y diagnostico
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace EtiquetadoraHmi
{
    internal class Etiquetadora
    {
        readonly object _hmi;
        readonly string _conexion;
        const string Tabla = "Etiquetadora";
        const string PantPrincipal = "Etiquetadora", PantAjustes = "Etq_Ajustes";
        const int NProd = 16;

        // ------------------------------------------------------------- paleta (tema claro)
        static Color C(uint argb) => Color.FromArgb(unchecked((int)argb));
        static readonly Color Fondo = C(0xFFE9EEF2), Panel = C(0xFFFFFFFF), Borde = C(0xFFC5CED6),
            Texto = C(0xFF1E2A33), TextoSuave = C(0xFF5F6F7C), Acento = C(0xFF0288D1),
            Verde = C(0xFF2E7D32), Rojo = C(0xFFC62828), Ambar = C(0xFFEF6C00), Apagado = C(0xFFCFD8DC),
            Inox = C(0xFFB8C1C8), InoxOsc = C(0xFF6E7A83), InoxClaro = C(0xFFDDE3E8), InoxMedio = C(0xFFA3AEB6),
            Boton = C(0xFFDCE3EA), Pista = C(0xFFE3E8EC), Blanco = C(0xFFFFFFFF), PanelSuave = C(0xFFF4F7F9),
            Negro = C(0xFF1B1F23), GuiaVerde = C(0xFF2FA866), Cadena = C(0xFF9AA6AE), CadenaOsc = C(0xFF7D8992),
            Soporte = C(0xFFEDE1BE), SoporteOsc = C(0xFFB89F62), EtqColor = C(0xFFFFFDF4), EtqBorde = C(0xFF9E9A8C),
            Garrafa = C(0xFFF6F8FA), GarrafaBorde = C(0xFFAEBAC3), GarrafaSombra = C(0xFFE1E7EC),
            Tapon = C(0xFF2443C4), TaponOsc = C(0xFF162C8C), Sensor = C(0xFF1565C0);

        public Etiquetadora(object hmi, string conexion) { _hmi = hmi; _conexion = conexion; }

        static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        static string P2(int k) => k.ToString("00");

        // ================================================================= TAGS
        readonly List<(string nombre, string plc, string tipo, bool rapido)> _tags = new List<(string, string, string, bool)>();
        void Tag(string nombre, string plc, string tipo, bool rapido = false) => _tags.Add((nombre, plc, tipo, rapido));

        static readonly string[] Entradas =
        {
            "S_VariadorOK", "S_SetaOK", "B_Entrada", "B_ProdA", "B_ProdB", "B_GapA", "B_GapB", "B_VerifA", "B_VerifB",
            "B_BobBajaA", "B_BobBajaB", "B_Salida", "B_SalidaLlena",
        };
        static readonly string[] SalidasBool = { "Y_Cinta", "Y_CabA", "Y_CabB", "Y_LuzVerde", "Y_LuzAmbar", "Y_LuzRoja" };
        static readonly string[] SalidasReal = { "Y_VelCinta", "Y_VelCabA", "Y_VelCabB" };

        static readonly string[] TextoFallo =
        {
            "Seta de emergencia pulsada", "Variador de la cinta en fallo", "Atasco en la entrada (fotocélula tapada)",
            "Cabezal A: sin etiquetas (bobina agotada)", "Cabezal A: banda rota / no ve el hueco", "Cabezal A: garrafa sin etiqueta",
            "Cabezal B: sin etiquetas (bobina agotada)", "Cabezal B: banda rota / no ve el hueco", "Cabezal B: garrafa sin etiqueta",
        };
        static readonly string[] TextoAviso =
        {
            "Bobina A casi agotada", "Bobina B casi agotada", "Máquina siguiente llena: cinta en espera", "Un cabezal deshabilitado",
        };

        static readonly (string tag, string plc, string tipo, string rotulo, string unidad)[] Parametros =
        {
            ("Par_VelCinta", "VelCinta", "Real", "Velocidad de cinta", "m/min"),
            ("Par_Hueco", "Hueco", "Real", "Hueco entre garrafas (entrada)", "mm"),
            ("Par_LargoEtq", "LargoEtq", "Real", "Largo de etiqueta", "mm"),
            ("Par_AltoEtq", "AltoEtq", "Real", "Alto de etiqueta", "mm"),
            ("Par_GapEtq", "GapEtq", "Real", "Hueco entre etiquetas (banda)", "mm"),
            ("Par_PosEtqA", "PosEtqA", "Real", "Posición etiqueta A (desde frontal)", "mm"),
            ("Par_PosEtqB", "PosEtqB", "Real", "Posición etiqueta B (desde frontal)", "mm"),
            ("Par_AjusteA", "AjusteA", "Real", "Ajuste velocidad banda A", "%"),
            ("Par_AjusteB", "AjusteB", "Real", "Ajuste velocidad banda B", "%"),
            ("Par_VelManual", "VelManual", "Real", "Velocidad banda en manual", "mm/s"),
            ("Par_Ancho", "AnchoProd", "Real", "Garrafa: ancho (avance)", "mm"),
            ("Par_Fondo", "FondoProd", "Real", "Garrafa: fondo", "mm"),
            ("Par_Alto", "AltoProd", "Real", "Garrafa: alto", "mm"),
            ("Par_EtqPorBobina", "EtqPorBobina", "Int", "Etiquetas por bobina", "etq"),
            ("Par_AvisoBobina", "AvisoBobina", "Int", "Aviso de bobina baja", "etq"),
            ("Par_TAtasco", "TAtascoMs", "DInt", "Tiempo de atasco en entrada", "ms"),
            ("Par_TSalida", "TSalidaMs", "DInt", "Espera máquina siguiente llena", "ms"),
        };

        public void CrearTags()
        {
            foreach (var e in Entradas) Tag(e, "DB_IO." + e, "Bool", true);
            foreach (var s in SalidasBool) Tag(s, "DB_IO." + s, "Bool", true);
            foreach (var s in SalidasReal) Tag(s, "DB_IO." + s, "Real", true);
            Tag("S_Enc", "DB_IO.S_EncCinta", "DInt", true);

            foreach (var (n, c, t) in new[]
            {
                ("Cmd_Marcha", "Marcha", "Bool"), ("Cmd_Paro", "Paro", "Bool"), ("Cmd_Reset", "Reset", "Bool"),
                ("Cmd_ResetCont", "ResetContadores", "Bool"), ("Cmd_CargarFormato", "CargarFormato", "Bool"),
                ("Cmd_AvanceA", "AvanceA", "Bool"), ("Cmd_AvanceB", "AvanceB", "Bool"),
                ("Cmd_CambioBobA", "CambioBobA", "Bool"), ("Cmd_CambioBobB", "CambioBobB", "Bool"),
                ("Cmd_Seta", "Seta", "Bool"), ("Cmd_Manual", "ModoManual", "Bool"), ("Cmd_JogCinta", "JogCinta", "Bool"),
                ("Cmd_HabA", "HabA", "Bool"), ("Cmd_HabB", "HabB", "Bool"), ("Cmd_PararSiFalta", "PararSiFalta", "Bool"),
                ("Cmd_Alimentacion", "Alimentacion", "Bool"), ("Cmd_Formato", "Formato", "Int"),
                ("Cfg_FactorVel", "FactorVel", "Real"),
                ("Sim_RoturaA", "Sim_RoturaA", "Bool"), ("Sim_RoturaB", "Sim_RoturaB", "Bool"),
                ("Sim_DespegueA", "Sim_DespegueA", "Real"), ("Sim_DespegueB", "Sim_DespegueB", "Real"),
                ("Sim_Atasco", "Sim_Atasco", "Bool"), ("Sim_SalidaBloq", "Sim_SalidaBloq", "Bool"),
                ("Sim_FalloVariador", "Sim_FalloVariador", "Bool"),
            }) Tag(n, "DB_Mando." + c, t);

            foreach (var (n, c, t, _, _) in Parametros) Tag(n, "DB_Param." + c, t);
            Tag("Par_Formato", "DB_Param.FormatoActivo", "Int");
            Tag("Par_NombreFormato", "DB_Param.NombreFormato", "String");
            for (int k = 1; k <= 3; k++) Tag($"Par_Form{k}", $"DB_Param.Formatos[{k}].Nombre", "String");

            const string E = "DB_Etiquetadora.";
            Tag("E_EnMarcha", E + "EnMarcha", "Bool", true);
            Tag("E_Manual", E + "Manual", "Bool");
            Tag("E_HayFallo", E + "HayFallo", "Bool", true);
            Tag("E_SalidaParo", E + "SalidaParo", "Bool");
            for (int n = 0; n < TextoFallo.Length; n++) Tag($"E_Fallo{n}", $"{E}Fallo[{n}]", "Bool");
            for (int n = 0; n < TextoAviso.Length; n++) Tag($"E_Aviso{n}", $"{E}Aviso[{n}]", "Bool");
            Tag("E_Estado", E + "Estado", "Int");
            Tag("E_Mensaje", E + "Mensaje", "String");
            Tag("E_Producidas", E + "Producidas", "DInt");
            Tag("E_Cadencia", E + "Cadencia", "Real");
            Tag("E_VelMedida", E + "VelMedida", "Real", true);
            Tag("E_Disp", E + "Disponibilidad", "Real");
            Tag("E_EtqA", E + "EtqA", "DInt");
            Tag("E_EtqB", E + "EtqB", "DInt");
            Tag("E_FaltasA", E + "FaltasA", "DInt");
            Tag("E_FaltasB", E + "FaltasB", "DInt");
            foreach (var c in new[] { "A", "B" })
            {
                Tag($"E_Est{c}", $"{E}Cab{c}.Estado", "Int", true);
                Tag($"E_Cola{c}", $"{E}Cab{c}.Cola", "Int");
                Tag($"E_Salt{c}", $"{E}Cab{c}.Saltadas", "DInt");
            }

            const string S = "DB_SimEtiquetadora.";
            Tag("S_Num", S + "Num", "Int");
            Tag("S_VelMin", S + "VelMin", "Real", true);
            Tag("S_Salidas", S + "Salidas", "DInt");
            for (int h = 1; h <= 2; h++)
            {
                string c = h == 1 ? "A" : "B", b = $"{S}Cab[{h}].";
                Tag($"S_{c}_Diam", b + "Diam", "Real", true);
                Tag($"S_{c}_DiamReb", b + "DiamReb", "Real", true);
                Tag($"S_{c}_Ang", b + "Ang", "Real", true);
                Tag($"S_{c}_AngReb", b + "AngReb", "Real", true);
                Tag($"S_{c}_Fase", b + "Fase", "Real", true);
                Tag($"S_{c}_Disp", b + "EtqDisp", "Real", true);
                Tag($"S_{c}_Colg", b + "Colgando", "Bool", true);
                Tag($"S_{c}_Bail", b + "Bailarin", "Real", true);
                Tag($"S_{c}_Bobina", b + "Bobina", "Int");
                Tag($"S_{c}_Perd", b + "Perdidas", "DInt");
                Tag($"S_{c}_Peg", b + "Pegadas", "DInt");
            }
            for (int k = 1; k <= NProd; k++)
            {
                string p = $"P{P2(k)}_", b = $"{S}Prod[{k}].";
                Tag(p + "Act", b + "Activo", "Bool", true);
                Tag(p + "X", b + "X", "Real", true);
                Tag(p + "Atasc", b + "Atascada", "Bool", true);
                Tag(p + "OffA", b + "EtqOff[1]", "Real", true);
                Tag(p + "LenA", b + "EtqLen[1]", "Real", true);
                Tag(p + "OffB", b + "EtqOff[2]", "Real", true);
                Tag(p + "LenB", b + "EtqLen[2]", "Real", true);
            }

            Console.WriteLine($"Creando {_tags.Count} tags HMI en la tabla '{Tabla}'...");
            var tablas = Ui.Prop(_hmi, "TagTables");
            // la tabla se reutiliza (borrarla y recrearla en la misma sesion falla en V20)
            var tabla = Ui.Buscar(tablas, Tabla) ?? Ui.Crear2(tablas, Tabla);
            var nombreTabla = Ui.Prop(tabla, "Name") as string ?? Tabla;
            var tags = Ui.Prop(_hmi, "Tags");

            // Los tags existentes se reutilizan en vez de borrarlos y recrearlos: recrearlos con
            // el mismo nombre deja datapoints duplicados en el Runtime ("name exists").
            int nuevos = 0, reutilizados = 0;
            var queridos = new HashSet<string>(_tags.Select(t => t.nombre));
            foreach (var (nombre, plc, tipo, rapido) in _tags)
            {
                object tag = Ui.Buscar(tags, nombre);
                if (tag != null) reutilizados++;
                else
                {
                    try { tag = Ui.CrearTag(tags, nombre, nombreTabla); nuevos++; }
                    catch (Exception ex) { Ui.Aviso($"Tag {nombre}: {Ui.Raiz(ex).Message}"); continue; }
                }
                Ui.Set(tag, "Connection", _conexion);
                PonerPlcTag(tag, nombre, plc);
                if (string.IsNullOrEmpty(Ui.Prop(tag, "DataType") as string)) Ui.Set(tag, "DataType", tipo);
                Ui.Set(tag, "AcquisitionCycle", rapido ? "T100ms" : "T250ms");
            }
            // quita de nuestra tabla los tags que ya no se usan
            int quitados = 0;
            if (Ui.Prop(tabla, "Tags") is IEnumerable enTabla)
                foreach (var t in enTabla.Cast<object>().ToList())
                    if (!queridos.Contains(Ui.Prop(t, "Name") as string ?? ""))
                        try { t.GetType().GetMethod("Delete", Type.EmptyTypes)?.Invoke(t, null); quitados++; } catch { }
            Console.WriteLine($"  tags: {nuevos} nuevos, {reutilizados} reutilizados, {quitados} quitados" +
                              (_sinPlc > 0 ? $", {_sinPlc} SIN VARIABLE DE PLC" : ""));
        }

        int _sinPlc;
        /// PlcTag sin comillas (DB_IO.B_ProdA); si TIA no lo acepta, con comillas ("DB_IO".B_ProdA).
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
            if (_sinPlc <= 3) Ui.Aviso($"Tag {nombre}: no encuentro {plc} en el PLC ({error?.Message.Split('\n').Last().Trim()})");
            else if (_sinPlc == 4) Ui.Aviso("... (mas tags sin variable de PLC; el total sale al final)");
        }

        // ================================================================= PRIMITIVAS
        object _scr;
        int _id;
        string Id(string pref) => $"{pref}_{++_id}";

        object NuevaPantalla(string nombre)
        {
            var screens = Ui.Prop(_hmi, "Screens");
            Ui.Borrar(screens, nombre);
            var s = Ui.Crear2(screens, nombre);
            Ui.Set(s, "Width", 1920);
            Ui.Set(s, "Height", 1080);
            Ui.Set(s, "BackColor", Fondo);
            _scr = s; _id = 0;
            return s;
        }

        object Items => Ui.Prop(_scr, "ScreenItems");

        object Geo(object it, int x, int y, int w, int h)
        {
            Ui.Set(it, "Left", x); Ui.Set(it, "Top", y);
            Ui.Set(it, "Width", Math.Max(1, w)); Ui.Set(it, "Height", Math.Max(1, h));
            return it;
        }

        object Rect(int x, int y, int w, int h, Color fondo, Color? borde = null, int grosor = 1)
        {
            var r = Geo(Ui.Crear(Items, "HmiRectangle", Id("Rect")), x, y, w, h);
            Ui.Set(r, "BackColor", fondo);
            Ui.Set(r, "BorderColor", borde ?? fondo);
            Ui.Set(r, "BorderWidth", grosor);
            return r;
        }

        /// Rectangulo dado por esquinas (en cualquier orden)
        object RectE(double x0, double y0, double x1, double y1, Color fondo, Color? borde = null, int grosor = 1) =>
            Rect((int)Math.Round(Math.Min(x0, x1)), (int)Math.Round(Math.Min(y0, y1)),
                 (int)Math.Round(Math.Abs(x1 - x0)), (int)Math.Round(Math.Abs(y1 - y0)), fondo, borde, grosor);

        bool _circuloOk = true, _circuloVolcado;
        /// Circulo. En V20 HmiCircle se coloca por el centro (CenterX/CenterY + Radius), no por Left/Top.
        /// Si la version no tiene HmiCircle, un cuadrado.
        object Circulo(double cx, double cy, double r, Color fondo, Color? borde = null, int grosor = 1)
        {
            int ri = Math.Max(1, (int)Math.Round(r));
            if (_circuloOk)
            {
                try
                {
                    var c = Ui.Crear(Items, "HmiCircle", Id("Circ"));
                    int x = (int)Math.Round(cx), y = (int)Math.Round(cy);
                    bool okX = Ui.SetSilencioso(c, x, "CenterX", "CenterPointX", "Left", "X") != null;
                    bool okY = Ui.SetSilencioso(c, y, "CenterY", "CenterPointY", "Top", "Y") != null;
                    if (!okX || !okY)
                    {
                        Ui.AvisoUnico("HmiCircle: no encuentro como colocar el centro (manda propiedades_HmiCircle.txt)");
                        if (!_circuloVolcado) { _circuloVolcado = true; Ui.VolcarPropiedades(c); }
                    }
                    Ui.Set(c, "Radius", ri);
                    Ui.Set(c, "BackColor", fondo);
                    Ui.Set(c, "BorderColor", borde ?? fondo);
                    Ui.Set(c, "BorderWidth", grosor);
                    return c;
                }
                catch (Exception ex)
                {
                    _circuloOk = false;
                    Ui.Aviso("HmiCircle no disponible (" + Ui.Raiz(ex).Message + "): las bobinas se dibujan cuadradas");
                }
            }
            return Rect((int)Math.Round(cx - ri), (int)Math.Round(cy - ri), 2 * ri, 2 * ri, fondo, borde, grosor);
        }

        /// Circulo con radio dinamico (el centro queda fijo: solo cambia Radius)
        object CirculoDin(double cx, double cy, double r0, string jsRadio, Color fondo, Color? borde = null, int grosor = 1)
        {
            var c = Circulo(cx, cy, r0, fondo, borde, grosor);
            string R = $"const r = Math.max(1, Math.round({jsRadio}));";
            if (_circuloOk) Din(c, "Radius", $"{R} return r;");
            else
            {
                Din(c, "Left", $"{R} return Math.round({N(cx)} - r);");
                Din(c, "Top", $"{R} return Math.round({N(cy)} - r);");
                Din(c, "Width", $"{R} return 2 * r;");
                Din(c, "Height", $"{R} return 2 * r;");
            }
            return c;
        }

        object Txt(int x, int y, int w, int h, string texto, int tam = 14, Color? color = null, bool centro = false)
        {
            var t = Geo(Ui.Crear(Items, "HmiText", Id("Txt")), x, y, w, h);
            Ui.Texto(t, "Text", texto);
            Ui.Set(t, "ForeColor", color ?? Texto);
            Ui.Set(Ui.Prop(t, "Font"), "Size", tam);
            Ui.SetEnum(t, "HorizontalTextAlignment", centro ? "Center" : "Left");
            Ui.SetEnum(t, "VerticalTextAlignment", "Center", "Middle");
            return t;
        }

        // formato: solo para Real ("{F1}", "{F2}"). Los enteros van sin formato (el {F0} no lo acepta V20).
        object Io(int x, int y, int w, int h, string tag, string formato = null, bool entrada = false,
                  int tam = 14, Color? color = null, bool derecha = false)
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

        static bool Claro(Color c) => 0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 150;

        object Btn(int x, int y, int w, int h, string texto, string script, Color fondo, int tam = 16)
        {
            var b = Geo(Ui.Crear(Items, "HmiButton", Id("Btn")), x, y, w, h);
            Ui.Texto(b, "Text", texto);
            Ui.Set(b, "BackColor", fondo);
            Ui.Set(b, "ForeColor", Claro(fondo) ? Texto : Color.White);
            Ui.Set(Ui.Prop(b, "Font"), "Size", tam);
            Ui.Evento(b, script);
            return b;
        }

        static readonly Regex ReTag = new Regex("Tags\\(\"([^\"]+)\"\\)");
        /// Dinamizacion por script; se dispara con todos los tags que lee el propio script.
        static void Din(object item, string prop, string js) =>
            Ui.ScriptDin(item, prop, js, ReTag.Matches(js).Cast<Match>().Select(m => m.Groups[1].Value).Distinct().ToArray());

        static string T(string tag) => $"Tags(\"{tag}\").Read()";
        static string Pulso(string tag) => $"Tags(\"{tag}\").Write(true);";
        static string Conmuta(string tag) => $"Tags(\"{tag}\").Write(!Tags(\"{tag}\").Read());";
        // V20: ChangeScreen(pantalla, ".") (sacado de un boton hecho a mano y convertido a script)
        static string Ir(string pantalla) => $"HMIRuntime.UI.SysFct.ChangeScreen(\"{pantalla}\", \".\");";

        /// boton que conmuta un Bool y se pinta del color "on" cuando esta a TRUE
        object BtnConmuta(int x, int y, int w, int h, string texto, string tag, uint on, int tam = 14)
        {
            var b = Btn(x, y, w, h, texto, Conmuta(tag), Boton, tam);
            Din(b, "BackColor", $"return {T(tag)} ? 0x{on:X8} : 0xFFDCE3EA;");
            Din(b, "ForeColor", $"return {T(tag)} ? 0xFFFFFFFF : 0xFF1E2A33;");
            return b;
        }

        /// LED cuadrado + rotulo; se enciende con el tag (Bool)
        void Led(int x, int y, string tag, string rotulo, uint on = 0xFF43A047, int ancho = 140)
        {
            var l = Rect(x, y + 3, 14, 14, Apagado, Borde);
            Din(l, "BackColor", $"return {T(tag)} ? 0x{on:X8} : 0xFFCFD8DC;");
            if (rotulo != null) Txt(x + 20, y, ancho - 20, 20, rotulo, 11, TextoSuave);
        }

        /// LED pequeno sin rotulo (sensores dibujados en la maquina)
        object LedMini(double x, double y, string tag, uint on = 0xFFFFC400, int lado = 8)
        {
            var l = Rect((int)Math.Round(x), (int)Math.Round(y), lado, lado, C(0xFF455A64), Negro);
            Din(l, "BackColor", $"return {T(tag)} ? 0x{on:X8} : 0xFF455A64;");
            return l;
        }

        /// Etiqueta pequena arriba y valor grande debajo (cabecera)
        void Kpi(int x, string etiqueta, string tag, string fmt, string unidad, Color? color = null)
        {
            Rect(x, 8, 160, 58, PanelSuave, Borde);
            Txt(x + 8, 10, 146, 18, etiqueta, 11, TextoSuave);
            Io(x + 6, 28, unidad == null ? 146 : 92, 34, tag, fmt, false, 20, color ?? Texto);
            if (unidad != null) Txt(x + 100, 34, 58, 26, unidad, 12, TextoSuave);
        }

        // ================================================================= GEOMETRIA
        // Las dos vistas comparten la escala horizontal: X (mm de cinta) -> px
        const double K = 0.37;                 // px por mm
        const double OX = 36 + K * 250;        // px de X = 0 (la cinta de entrada empieza en X = -250)
        static double Px(double mm) => OX + K * mm;
        static string JPx(string exprMm) => $"({N(OX)} + {N(K)} * ({exprMm}))";

        const double XEnt = -250, LCinta = 3600, XFin = 3850;
        static readonly double[] Tip = { 0, 1800, 1250 };      // punta de la pala A (1) y B (2)
        const double DistSensor = 250, DistVerif = 320, XSal = 3450;

        // PLANTA
        const int YC = 318;                    // eje de la cinta
        const double FaceOff = 25;             // px del eje a la cara de la garrafa (fondo 130 mm)
        // ALZADO
        const int YB = 806;                    // plano de la cinta (apoyo de las garrafas)

        const string JW = "Tags(\"Par_Ancho\").Read()", JH = "Tags(\"Par_Alto\").Read()", JD = "Tags(\"Par_Fondo\").Read()",
                     JL = "Tags(\"Par_LargoEtq\").Read()", JAE = "Tags(\"Par_AltoEtq\").Read()", JG = "Tags(\"Par_GapEtq\").Read()";

        // ================================================================= PANTALLAS
        public void CrearPantallas()
        {
            Console.WriteLine($"Creando pantalla {PantPrincipal}...");
            PantallaPrincipal();
            Console.WriteLine($"Creando pantalla {PantAjustes}...");
            PantallaAjustes();

            // pantalla de inicio: en V20 StartScreen es el nombre (string)
            var rt = Ui.Prop(_hmi, "RuntimeSettings");
            var p = rt?.GetType().GetProperty("StartScreen");
            if (p != null)
            {
                try
                {
                    if (p.PropertyType == typeof(string)) p.SetValue(rt, PantPrincipal);
                    else p.SetValue(rt, Ui.Buscar(Ui.Prop(_hmi, "Screens"), PantPrincipal));
                }
                catch (Exception ex) { Ui.Aviso($"Pantalla inicial: {Ui.Raiz(ex).Message} (ponla a mano: {PantPrincipal})"); }
            }
        }

        // ------------------------------------------------------------- comunes
        const string JsEstado =
            "if (Tags(\"Cmd_Seta\").Read()) return 'EMERGENCIA'; const e = Tags(\"E_Estado\").Read();" +
            " if (e === 4) return 'FALLO'; if (e === 3) return 'MANUAL'; if (e === 5) return 'EN ESPERA (salida llena)';" +
            " if (e === 1) return 'ETIQUETANDO'; return 'PARADA';";

        void Cabecera(string subtitulo)
        {
            Rect(0, 0, 1920, 112, Panel, Borde);
            Rect(0, 0, 1920, 5, Acento);                                   // franja superior
            Rect(0, 109, 1920, 3, C(0xFF1B2631));                          // filete inferior
            Txt(24, 10, 420, 34, "ETIQUETADORA DOBLE CARA", 22, Texto);
            Rect(452, 16, 118, 22, Acento);
            Txt(452, 16, 118, 22, "GEMELO DIGITAL", 10, Blanco, true);
            Txt(24, 44, 620, 20, subtitulo, 12, TextoSuave);
            var led = Rect(24, 72, 26, 26, Apagado, Borde);
            Din(led, "BackColor",
                $"if ({T("E_HayFallo")} || {T("Cmd_Seta")}) return 0xFFC62828;" +
                $" if ({T("E_SalidaParo")}) return 0xFFEF6C00; if ({T("E_EnMarcha")}) return 0xFF2E7D32;" +
                $" if ({T("E_Manual")}) return 0xFFEF6C00; return 0xFF90A4AE;");
            var est = Txt(58, 70, 330, 30, "PARADA", 18);
            Din(est, "Text", JsEstado);
            var fmt = Txt(392, 72, 250, 26, "", 13, TextoSuave);
            Din(fmt, "Text", $"return 'Formato: ' + {T("Par_NombreFormato")};");

            int x = 660;
            Kpi(x, "Garrafas", "E_Producidas", null, null, Acento);
            Kpi(x += 168, "Cadencia", "E_Cadencia", "{F1}", "u/min", Verde);
            Kpi(x += 168, "Velocidad cinta", "E_VelMedida", "{F1}", "m/min");
            Kpi(x += 168, "Etiquetas A", "E_EtqA", null, null);
            Kpi(x += 168, "Etiquetas B", "E_EtqB", null, null);
            Rect(x += 168, 8, 160, 58, PanelSuave, Borde);
            Txt(x + 8, 10, 146, 18, "Sin etiqueta (A / B)", 11, TextoSuave);
            var sin = Txt(x + 8, 30, 146, 30, "0 / 0", 20, Rojo);
            Din(sin, "Text", $"return {T("E_FaltasA")} + ' / ' + {T("E_FaltasB")};");
            Kpi(x += 168, "Disponibilidad", "E_Disp", "{F1}", "%");
            Io(660, 74, 1240, 30, "E_Mensaje", null, false, 15, Ambar);
        }

        void BarraInferior(string actual)
        {
            Rect(0, 956, 1920, 124, Panel, Borde);
            int y = 966, h = 70;
            Btn(16, y, 130, h, "Marcha", Pulso("Cmd_Marcha"), Verde);
            Btn(154, y, 130, h, "Paro", Pulso("Cmd_Paro"), C(0xFF8E2424));
            Btn(292, y, 120, h, "Reset", Pulso("Cmd_Reset"), C(0xFF5D4037));
            var modo = Btn(420, y, 150, h, "Modo AUTO", Conmuta("Cmd_Manual"), Boton);
            Din(modo, "Text", $"return {T("Cmd_Manual")} ? 'Modo MANUAL' : 'Modo AUTO';");
            Din(modo, "BackColor", $"return {T("Cmd_Manual")} ? 0xFFEF6C00 : 0xFFDCE3EA;");
            Din(modo, "ForeColor", $"return {T("Cmd_Manual")} ? 0xFFFFFFFF : 0xFF1E2A33;");
            var ali = BtnConmuta(578, y, 170, h, "Entrada de\ngarrafas", "Cmd_Alimentacion", 0xFF00838F, 14);
            BtnConmuta(756, y, 130, h, "Etiqueta A", "Cmd_HabA", 0xFF1565C0, 14);
            BtnConmuta(894, y, 130, h, "Etiqueta B", "Cmd_HabB", 0xFF1565C0, 14);
            var seta = Btn(1032, y, 130, h, "SETA", Conmuta("Cmd_Seta"), Rojo, 18);
            Din(seta, "Text", $"return {T("Cmd_Seta")} ? 'SETA\\nPULSADA' : 'SETA';");
            Din(seta, "BackColor", $"return {T("Cmd_Seta")} ? 0xFFFF1744 : 0xFFB71C1C;");
            Txt(1176, y, 150, 22, "Velocidad simulación x", 12, TextoSuave);
            Io(1176, y + 26, 90, 34, "Cfg_FactorVel", "{F2}", true, 18);
            Btn(1272, y + 26, 34, 34, "½", "Tags(\"Cfg_FactorVel\").Write(Math.max(0.05, Tags(\"Cfg_FactorVel\").Read() / 2));", Boton, 12);
            Btn(1310, y + 26, 34, 34, "1", "Tags(\"Cfg_FactorVel\").Write(1.0);", Boton, 12);
            Btn(1348, y + 26, 34, 34, "×2", "Tags(\"Cfg_FactorVel\").Write(Math.min(10, Tags(\"Cfg_FactorVel\").Read() * 2));", Boton, 12);
            Btn(1530, y, 170, h, "Máquina", Ir(PantPrincipal), actual == PantPrincipal ? Acento : Boton);
            Btn(1708, y, 196, h, "Ajustes / manual", Ir(PantAjustes), actual == PantAjustes ? Acento : Boton);
        }

        // ------------------------------------------------------------- PRINCIPAL
        void PantallaPrincipal()
        {
            NuevaPantalla(PantPrincipal);
            Cabecera("Siemens S7-1500 · PLCSIM · cabezal A (operario) y cabezal B (lado opuesto)");

            Rect(16, 122, 1548, 826, Panel, Borde);
            Txt(30, 124, 600, 20, "PLANTA · vista desde arriba", 12, TextoSuave);
            var flecha = Txt(1300, 124, 250, 20, "avance de la cinta  ▶▶", 12, TextoSuave);
            Din(flecha, "ForeColor", $"return {T("E_VelMedida")} > 0.1 ? 0xFF2E7D32 : 0xFF5F6F7C;");

            Planta();
            Rect(24, 482, 1532, 2, Borde);
            Txt(30, 486, 700, 20, "ALZADO · desde el lado del operario (como la cámara del vídeo)", 12, TextoSuave);
            Alzado();

            CabezalPanel(1574, 122, 1);
            CabezalPanel(1574, 336, 2);
            Produccion(1574, 550);
            Fallos(1574, 690);

            BarraInferior(PantPrincipal);
        }

        // ============================================================== PLANTA
        void Planta()
        {
            // bancada de la cinta (perfil de inox) y cadena
            RectE(Px(XEnt) - 4, YC - 33, Px(XFin), YC + 33, InoxClaro, Inox);
            RectE(Px(XEnt), YC - 21, Px(0) - 2, YC + 21, C(0xFFAFB9C0), CadenaOsc);          // cinta de entrada
            RectE(Px(0), YC - 21, Px(LCinta), YC + 21, Cadena, CadenaOsc);                    // cinta de la etiquetadora
            RectE(Px(LCinta) + 2, YC - 21, Px(XFin), YC + 21, C(0xFFAFB9C0), CadenaOsc);     // a la maquina siguiente
            // tablillas de la cadena: se mueven con el encoder
            const double paso = 150;
            int n = (int)(LCinta / paso);
            for (int i = 0; i < n; i++)
            {
                var t = Rect((int)Px(i * paso), YC - 20, 2, 40, CadenaOsc);
                Din(t, "Left", $"const e = {T("S_Enc")} / 10; return Math.round({JPx($"(({i * paso} + e) % {N(LCinta)})")});");
            }
            for (double x = XEnt + 40; x < 0; x += paso) Rect((int)Px(x), YC - 20, 2, 40, CadenaOsc);
            for (double x = LCinta + 60; x < XFin; x += paso) Rect((int)Px(x), YC - 20, 2, 40, CadenaOsc);
            // guias laterales verdes
            foreach (int s in new[] { -1, 1 })
            {
                RectE(Px(XEnt), YC + s * (FaceOff + 2), Px(XFin), YC + s * (FaceOff + 6), GuiaVerde, C(0xFF1E7A48));
            }

            // cabezales (debajo de las garrafas, que pasan por encima de la cadena)
            CabezalPlanta(2);
            CabezalPlanta(1);

            // fotocelula de entrada y de salida
            SensorBarrera(0, "B_Entrada", "FC entrada");
            SensorBarrera(XSal, "B_Salida", "FC salida");

            // garrafas
            for (int k = 1; k <= NProd; k++) GarrafaPlanta(k);

            // leyenda
            int lx = 1180, ly = 150;
            foreach (var (col, txt) in new[] { (Sensor, "fotocélula de producto"), (C(0xFF6A1B9A), "sensor de verificación"),
                                               (C(0xFF263238), "sensor de hueco (horquilla)"), (Negro, "cepillo de asentado") })
            {
                Rect(lx, ly + 3, 12, 12, col, Negro);
                Txt(lx + 18, ly, 200, 18, txt, 10, TextoSuave);
                ly += 20;
            }
        }

        void SensorBarrera(double x, string tag, string rotulo)
        {
            double px = Px(x);
            var haz = Rect((int)px - 1, YC - 30, 2, 60, C(0x55E53935));
            Din(haz, "BackColor", $"return {T(tag)} ? 0xFFE53935 : 0x55E53935;");
            Rect((int)px - 6, YC + 30, 12, 12, Sensor, Negro);
            Rect((int)px - 5, YC - 42, 10, 10, Inox, InoxOsc);           // reflector
            LedMini(px - 3, YC + 32, tag);
            Txt((int)px - 40, YC + 42, 80, 16, rotulo, 9, TextoSuave, true);
        }

        /// Un cabezal visto desde arriba. h = 1 (A, lado operario, abajo) o 2 (B, lado opuesto, arriba)
        void CabezalPlanta(int h)
        {
            string c = h == 1 ? "A" : "B";
            int s = h == 1 ? 1 : -1;                         // hacia fuera de la cinta
            double tip = Tip[h], xt = Px(tip);
            double yF = YC + s * FaceOff;                    // cara de la garrafa
            double Y(double mm) => yF + s * K * mm;          // mm hacia fuera desde la cara
            double X(double mm) => Px(tip + mm);             // mm a lo largo de la cinta desde la pala

            // placa base del cabezal (por fuera de la guia)
            RectE(X(-470), Y(95), X(110), Y(350), InoxClaro, Inox, 2);
            RectE(X(-470), Y(95), X(110), Y(104), Inox, InoxOsc);
            RectE(X(-90), Y(30), X(20), Y(95), Inox, InoxOsc);                                  // brazo hasta la pala

            // bobina de etiquetas (desenrollado) y rebobinador del soporte
            double ux = X(-330), uy = Y(222), rx = X(-95), ry = Y(222);
            Circulo(ux, uy, K * 152, C(0xFFCDD5DB), InoxOsc);                                   // plato
            var rollo = CirculoDin(ux, uy, K * 150, $"{N(K / 2)} * {T($"S_{c}_Diam")}", C(0xFFFBF7EA), C(0xFFB9AE8E));
            Din(rollo, "BackColor", $"return {T($"B_BobBaja{c}")} ? 0xFFFFE0B2 : 0xFFFBF7EA;");
            Circulo(ux, uy, K * 38, C(0xFF8D6E63), C(0xFF5D4037));                              // mandril de carton
            Radios(ux, uy, $"S_{c}_Ang", $"S_{c}_Diam", s);
            Circulo(rx, ry, K * 116, C(0xFFCDD5DB), InoxOsc);
            CirculoDin(rx, ry, K * 40, $"{N(K / 2)} * {T($"S_{c}_DiamReb")}", Soporte, SoporteOsc);
            Circulo(rx, ry, K * 30, InoxOsc, Negro);
            Radios(rx, ry, $"S_{c}_AngReb", $"S_{c}_DiamReb", s);

            // recorrido de la banda: bobina -> rodillo -> bailarin -> paralela a la cinta -> pala
            double yw = Y(40), yr = Y(54);
            var tramo = Rect((int)(ux + K * 75), (int)Math.Min(yw, uy), 2, (int)Math.Abs(uy - yw), C(0xFFB9AE8E));
            Din(tramo, "Left", $"return Math.round({N(ux)} + {N(K / 2)} * {T($"S_{c}_Diam")} - 1);");
            RectE(X(-470) + 6, yw - 1.5, X(-14), yw + 1.5, C(0xFFFBF7EA), C(0xFFB9AE8E));        // banda con etiquetas
            RectE(rx, yr - 1, X(-14), yr + 1, Soporte, SoporteOsc);                              // soporte de vuelta
            var vuelta = Rect((int)(rx - K * 40), (int)Math.Min(yr, ry), 2, (int)Math.Abs(ry - yr), SoporteOsc);
            Din(vuelta, "Left", $"return Math.round({N(rx)} - {N(K / 2)} * {T($"S_{c}_DiamReb")} - 1);");
            Circulo(X(-250), yw, 5, Inox, InoxOsc);                                              // rodillos de reenvio
            Circulo(X(-150), yw, 4, Inox, InoxOsc);
            // bailarin: brazo que se mueve cuando tira el motor
            var bail = Rect((int)X(-205) - 3, (int)yw, 7, 7, C(0xFF546E7A), Negro);
            Din(bail, "Top", $"return Math.round({N(yw)} + {N(s * K * 45)} * (1 - {T($"S_{c}_Bail")} / 100)) - 3;");
            // motor paso a paso con su rodillo de traccion
            var mot = Circulo(X(-55), yr, 7, C(0xFF37474F), Negro, 2);
            Din(mot, "BackColor", $"return {T($"Y_Cab{c}")} ? 0xFF43A047 : 0xFF37474F;");
            // sensor de hueco (horquilla) sobre la banda
            RectE(X(-125), yw - K * 12, X(-110), yw + K * 12, C(0xFF263238), Negro);
            LedMini(X(-125), yw + s * K * 18 - (s > 0 ? 0 : 7), $"B_Gap{c}", 0xFF00E5FF, 7);
            // pala de despegue (cuna que llega hasta la cara de la garrafa) y cepillo
            RectE(X(-45), Y(28), X(0), Y(58), C(0xFF78909C), C(0xFF37474F));
            RectE(X(-10), Y(2), X(0), Y(28), C(0xFF78909C), C(0xFF37474F));
            RectE(X(6), Y(-1), X(70), Y(12), Negro, Negro);
            RectE(X(30), Y(12), X(46), Y(30), C(0xFF37474F), Negro);
            // fotocelula de producto (antes de la pala) y verificacion (despues del cepillo)
            double xp = Px(tip - DistSensor);
            var hazP = Rect((int)xp - 1, YC - 30, 2, 60, C(0x55E53935));
            Din(hazP, "BackColor", $"return {T($"B_Prod{c}")} ? 0xFFE53935 : 0x55E53935;");
            RectE(xp - 6, Y(6), xp + 6, Y(32), Sensor, Negro);
            LedMini(xp - 3, Y(19) - 4, $"B_Prod{c}");
            double xv = Px(tip + DistVerif);
            RectE(xv - 6, Y(6), xv + 6, Y(32), C(0xFF6A1B9A), Negro);
            LedMini(xv - 3, Y(19) - 4, $"B_Verif{c}", 0xFF76FF03);
            // etiqueta que asoma por la pala sin garrafa delante
            var colg = Rect((int)xt, (int)Math.Min(Y(-6), Y(-2)), 1, 4, EtqColor, Rojo);
            Din(colg, "Width", $"return Math.max(1, Math.round({N(K)} * {T($"S_{c}_Disp")}));");
            Din(colg, "Visible", $"return {T($"S_{c}_Colg")} && {T($"S_{c}_Disp")} > 3;");
            // insignia del cabezal
            int iy = (int)(s > 0 ? Y(318) - 26 : Y(318));
            var ins = Rect((int)X(110) - 32, iy, 26, 26, Acento, Blanco, 2);
            Din(ins, "BackColor", $"const e = {T($"E_Est{c}")}; return e === 9 ? 0xFFC62828 : (e === 1 || e === 2 ? 0xFF2E7D32 : (e === 3 ? 0xFF90A4AE : 0xFF0288D1));");
            Txt((int)X(110) - 32, iy, 26, 26, c, 14, Blanco, true);
        }

        /// 3 marcas que giran sobre una bobina (se ve girar y cambiar de diametro)
        void Radios(double cx, double cy, string tagAng, string tagDiam, int sentido)
        {
            for (int k = 0; k < 3; k++)
            {
                string a = $"const a = ({sentido} * {T(tagAng)} + {k * 120}) * Math.PI / 180; const r = {N(K * 0.5 * 0.72)} * {T(tagDiam)};";
                var m = Rect((int)cx, (int)cy, 5, 5, C(0xFF8D6E63), C(0xFF5D4037));
                Din(m, "Left", $"{a} return Math.round({N(cx)} + r * Math.cos(a) - 2);");
                Din(m, "Top", $"{a} return Math.round({N(cy)} + r * Math.sin(a) - 2);");
            }
        }

        // -------------------------------------------------------------- garrafas en planta
        string PT(int k, string campo) => T($"P{P2(k)}_{campo}");

        /// pieza de la garrafa en planta: fracciones de su ancho (avance) y fondo
        object PiezaPlanta(int k, double fx, double fy, double fw, double fh, Color fondo, Color borde)
        {
            var r = Rect(0, 0, 4, 4, fondo, borde);
            Din(r, "Left", $"const w = {JW}; return Math.round({JPx($"{PT(k, "X")} - w + {N(fx)} * w")});");
            Din(r, "Width", $"return Math.max(1, Math.round({N(K * fw)} * {JW}));");
            Din(r, "Top", $"const d = {JD}; return Math.round({YC} - {N(K / 2)} * d + {N(fy * K)} * d);");
            Din(r, "Height", $"return Math.max(1, Math.round({N(K * fh)} * {JD}));");
            Din(r, "Visible", $"return {PT(k, "Act")};");
            return r;
        }

        void GarrafaPlanta(int k)
        {
            var cuerpo = PiezaPlanta(k, 0, 0, 1, 1, Garrafa, GarrafaBorde);
            Din(cuerpo, "BackColor", $"return {PT(k, "Atasc")} ? 0xFFFFCDD2 : 0xFFF6F8FA;");
            PiezaPlanta(k, 0.06, 0.30, 0.50, 0.40, C(0xFFE8EDF1), GarrafaBorde);    // asa
            PiezaPlanta(k, 0.14, 0.42, 0.34, 0.16, C(0xFFCFD8DC), C(0xFFB0BEC5));   // hueco del asa
            PiezaPlanta(k, 0.66, 0.30, 0.24, 0.40, Tapon, TaponOsc);                // tapon
            // etiquetas: A en la cara del operario (abajo), B en la cara opuesta (arriba)
            foreach (var (c, s) in new[] { ("A", 1), ("B", -1) })
            {
                var e = Rect(0, 0, 4, 4, EtqColor, C(0xFF5D4037));
                Din(e, "Left", $"return Math.round({JPx($"{PT(k, "X")} - {PT(k, "Off" + c)} - {PT(k, "Len" + c)}")});");
                Din(e, "Width", $"return Math.max(1, Math.round({N(K)} * {PT(k, "Len" + c)}));");
                Din(e, "Top", s > 0 ? $"return Math.round({YC} + {N(K / 2)} * {JD});"
                                    : $"return Math.round({YC} - {N(K / 2)} * {JD}) - 4;");
                Ui.Set(e, "Height", 4);
                Din(e, "Visible", $"return {PT(k, "Act")} && {PT(k, "Len" + c)} > 0;");
            }
        }

        // ============================================================== ALZADO
        void Alzado()
        {
            // nave: suelo
            Rect(24, 936, 1532, 6, C(0xFFB0BAC2));

            // ---- fondo (detras de las garrafas)
            CajaHmi();
            RectE(Px(XEnt), YB - K * 62, Px(XFin), YB - K * 56, GuiaVerde, C(0xFF1E7A48));           // guia trasera
            CabezalAlzado(2, delante: false);

            // ---- garrafas
            for (int k = 1; k <= NProd; k++) GarrafaAlzado(k);

            // ---- delante de las garrafas
            Bancada();
            CabezalAlzado(1, delante: true);
        }

        void Bancada()
        {
            // guia delantera verde con su pletina de inox y postes con pomos negros (como en el video)
            RectE(Px(XEnt), YB - K * 58, Px(XFin), YB - K * 50, GuiaVerde, C(0xFF1E7A48));
            RectE(Px(XEnt), YB - K * 50, Px(XFin), YB - K * 42, Inox, InoxOsc);
            foreach (double x in new[] { -120.0, 420, 980, 2150, 2700, 3250, 3720 })
            {
                double px = Px(x);
                RectE(px - 2, YB - K * 42, px + 2, YB + 30, Inox, InoxOsc);
                RectE(px - 9, YB - K * 50 - 2, px + 9, YB - K * 50 + 12, Negro);                   // pinza
                RectE(px - 4, YB - K * 50 + 12, px + 4, YB - K * 50 + 22, Negro);
                RectE(px + 9, YB - K * 50 + 3, px + 26, YB - K * 50 + 7, InoxMedio, InoxOsc);       // varilla del pomo
            }
            // cadena y bancada
            RectE(Px(XEnt), YB, Px(XFin), YB + 8, Cadena, CadenaOsc);
            RectE(Px(XEnt), YB + 8, Px(0) - 2, YB + 30, InoxMedio, InoxOsc);                         // cinta de entrada
            RectE(Px(0), YB + 8, Px(LCinta), YB + 30, InoxClaro, InoxOsc);
            RectE(Px(LCinta) + 2, YB + 8, Px(XFin), YB + 30, InoxMedio, InoxOsc);
            // armario de la maquina (inox) con puertas, patas niveladoras
            RectE(Px(-60), YB + 30, Px(3700), 918, C(0xFFD3DADF), InoxOsc);
            for (double x = 260; x < 3600; x += 560) RectE(Px(x), YB + 34, Px(x) + 1, 914, InoxOsc);
            foreach (double x in new[] { -40.0, 1180, 2440, 3680 })
                RectE(Px(x) - 6, 918, Px(x) + 6, 936, Negro);
            Txt((int)Px(80), YB + 40, 260, 18, "ETIQUETADORA DOBLE CARA", 10, InoxOsc);
            // fotocelulas de entrada y salida
            foreach (var (x, tag) in new[] { (0.0, "B_Entrada"), (XSal, "B_Salida") })
            {
                RectE(Px(x) - 6, YB - K * 42 + 2, Px(x) + 6, YB - K * 42 + 16, Sensor, Negro);
                LedMini(Px(x) - 3, YB - K * 42 + 4, tag, 0xFFFFC400, 6);
            }
        }

        void CajaHmi()
        {
            // caja de inox con el panel tactil y la baliza (a la derecha, detras de la cinta)
            int x0 = 1386, x1 = 1540;
            Rect(x0, 600, x1 - x0, YB - 600, C(0xFFD9DFE4), InoxOsc);
            Rect(x0 + 6, 606, x1 - x0 - 12, 10, InoxClaro);
            Rect(x0 + 14, 548, 4, 52, InoxOsc);
            Rect(x0 + 2, 528, 130, 78, C(0xFF5B6770), Negro, 2);                // marco del panel
            Rect(x0 + 8, 534, 118, 66, C(0xFF2B6CB0), Negro);                  // pantalla
            Rect(x0 + 12, 538, 110, 10, C(0xFF90CAF9));
            for (int i = 0; i < 4; i++) Rect(x0 + 14, 553 + i * 11, 40 + (i * 13) % 30, 6, C(0xFFE3F2FD));
            Rect(x0 + 84, 556, 32, 30, C(0xFF64B5F6));
            // baliza
            int bx = x1 - 22;
            Rect(bx + 6, 524, 4, 76, Negro);
            foreach (var (tag, on, off, y) in new[]
                     { ("Y_LuzRoja", 0xFFFF1744u, 0xFF6D2A2Au, 494), ("Y_LuzAmbar", 0xFFFFAB00u, 0xFF6D5A2Au, 506), ("Y_LuzVerde", 0xFF00E676u, 0xFF2A5A3Au, 518) })
            {
                var l = Rect(bx, y, 16, 12, C(off), Negro);
                Din(l, "BackColor", $"return {T(tag)} ? 0x{on:X8} : 0x{off:X8};");
            }
            Rect(bx - 1, 490, 18, 4, Negro);
        }

        // -------------------------------------------------------------- garrafas en alzado
        /// pieza de la garrafa en alzado: fracciones de su ancho y de su alto (0 = arriba)
        object PiezaAlzado(int k, double fx, double fy, double fw, double fh, Color fondo, Color borde)
        {
            var r = Rect(0, 0, 4, 4, fondo, borde);
            Din(r, "Left", $"const w = {JW}; return Math.round({JPx($"{PT(k, "X")} - w + {N(fx)} * w")});");
            Din(r, "Width", $"return Math.max(1, Math.round({N(K * fw)} * {JW}));");
            Din(r, "Top", $"const h = {JH}; return Math.round({YB} - {N(K)} * h + {N(fy * K)} * h);");
            Din(r, "Height", $"return Math.max(1, Math.round({N(K * fh)} * {JH}));");
            Din(r, "Visible", $"return {PT(k, "Act")};");
            return r;
        }

        void GarrafaAlzado(int k)
        {
            // garrafa de 5 L como la del video: asa a la izquierda (atras), boca con tapon azul delante
            PiezaAlzado(k, 0.03, 0.02, 0.56, 0.12, C(0xFFEFF3F6), GarrafaBorde);          // asa
            PiezaAlzado(k, 0.12, 0.035, 0.38, 0.065, C(0xFFD5DCE1), C(0xFFB8C3CB));        // hueco del asa
            PiezaAlzado(k, 0.66, 0.035, 0.20, 0.08, Garrafa, GarrafaBorde);                // cuello
            PiezaAlzado(k, 0.63, -0.03, 0.26, 0.07, Tapon, TaponOsc);                      // tapon
            PiezaAlzado(k, 0.63, 0.025, 0.26, 0.015, TaponOsc, TaponOsc);                  // precinto
            var cuerpo = PiezaAlzado(k, 0, 0.12, 1, 0.88, Garrafa, GarrafaBorde);
            Din(cuerpo, "BackColor", $"return {PT(k, "Atasc")} ? 0xFFFFCDD2 : 0xFFF6F8FA;");
            PiezaAlzado(k, 0.86, 0.13, 0.13, 0.86, GarrafaSombra, GarrafaSombra);          // sombra lateral
            PiezaAlzado(k, 0.05, 0.12, 0.90, 0.02, C(0xFFE6ECF0), C(0xFFE6ECF0));          // hombro
            PiezaAlzado(k, 0.02, 0.97, 0.96, 0.03, C(0xFFD0D8DE), C(0xFFD0D8DE));          // base

            // etiqueta A (cara del operario), centrada en la altura de la garrafa
            string jTop = $"Math.round({YB} - {N(K / 2)} * {JH} - {N(K / 2)} * {JAE})";
            var e = Rect(0, 0, 4, 4, EtqColor, EtqBorde);
            Din(e, "Left", $"return Math.round({JPx($"{PT(k, "X")} - {PT(k, "OffA")} - {PT(k, "LenA")}")});");
            Din(e, "Width", $"return Math.max(1, Math.round({N(K)} * {PT(k, "LenA")}));");
            Din(e, "Top", $"return {jTop};");
            Din(e, "Height", $"return Math.max(1, Math.round({N(K)} * {JAE}));");
            Din(e, "Visible", $"return {PT(k, "Act")} && {PT(k, "LenA")} > 0;");
            // impresion de la etiqueta (solo cuando ya esta entera)
            string jEntera = $"return {PT(k, "Act")} && {PT(k, "LenA")} >= {JL} - 0.5;";
            string jIzq = $"{JPx($"{PT(k, "X")} - {PT(k, "OffA")} - {JL}")}";
            var t1 = Txt(0, 0, 50, 16, "-10 °C", 11, Negro, true);
            Din(t1, "Left", $"return Math.round({jIzq});");
            Din(t1, "Width", $"return Math.max(1, Math.round({N(K)} * {JL}));");
            Din(t1, "Top", $"return {jTop} + Math.round({N(K * 0.30)} * {JAE}) - 8;");
            Din(t1, "Visible", jEntera);
            var t0 = Rect(0, 0, 4, 2, Negro);
            Din(t0, "Left", $"return Math.round({jIzq} + {N(K * 0.25)} * {JL});");
            Din(t0, "Width", $"return Math.max(1, Math.round({N(K * 0.5)} * {JL}));");
            Din(t0, "Top", $"return {jTop} + Math.round({N(K * 0.12)} * {JAE});");
            Din(t0, "Visible", jEntera);
            var cb = Rect(0, 0, 4, 4, C(0xFF263238));
            Din(cb, "Left", $"return Math.round({jIzq} + {N(K * 0.22)} * {JL});");
            Din(cb, "Width", $"return Math.max(1, Math.round({N(K * 0.56)} * {JL}));");
            Din(cb, "Top", $"return {jTop} + Math.round({N(K * 0.62)} * {JAE});");
            Din(cb, "Height", $"return Math.max(2, Math.round({N(K * 0.18)} * {JAE}));");
            Din(cb, "Visible", jEntera);
        }

        // -------------------------------------------------------------- cabezales en alzado
        /// Etiquetas que avanzan por la banda hasta la pala. j = 0 la que esta saliendo.
        void EtiquetasBanda(string c, double tip, double ws, int dy, Color fondo, Color borde)
        {
            for (int j = 0; j < 5; j++)
            {
                string ab = $"const L = {JL}; const P = L + {JG}; const lead = {N(tip)} - {j} * P + {T($"S_{c}_Fase")};" +
                            $" const a = Math.max(lead - L, {N(ws)}); const b = Math.min(lead, {N(tip)});";
                string jTop = $"Math.round({YB} - {N(K / 2)} * {JH} - {N(K / 2)} * {JAE}) + {dy}";
                var e = Rect(0, 0, 4, 4, fondo, borde);
                Din(e, "Left", $"{ab} return Math.round({JPx("a")});");
                Din(e, "Width", $"{ab} return Math.max(1, Math.round({N(K)} * (b - a)));");
                Din(e, "Top", $"return {jTop};");
                Din(e, "Height", $"return Math.max(1, Math.round({N(K)} * {JAE}));");
                Din(e, "Visible", $"{ab} return b - a > 0.5;");
                // impresion: solo si la etiqueta esta entera sobre la banda
                string ent = $"{ab} return lead - L >= {N(ws)} && lead <= {N(tip)};";
                var t = Txt(0, 0, 50, 16, "-10 °C", 10, C(0xFF37474F), true);
                Din(t, "Left", $"{ab} return Math.round({JPx("lead - L")});");
                Din(t, "Width", $"return Math.max(1, Math.round({N(K)} * {JL}));");
                Din(t, "Top", $"return {jTop} + Math.round({N(K * 0.30)} * {JAE}) - 8;");
                Din(t, "Visible", ent);
                var cb = Rect(0, 0, 4, 4, C(0xFF455A64));
                Din(cb, "Left", $"{ab} return Math.round({JPx("lead - 0.78 * L")});");
                Din(cb, "Width", $"return Math.max(1, Math.round({N(K * 0.56)} * {JL}));");
                Din(cb, "Top", $"return {jTop} + Math.round({N(K * 0.62)} * {JAE});");
                Din(cb, "Height", $"return Math.max(2, Math.round({N(K * 0.18)} * {JAE}));");
                Din(cb, "Visible", ent);
            }
        }

        void CabezalAlzado(int h, bool delante)
        {
            string c = h == 1 ? "A" : "B";
            double tip = Tip[h], xt = Px(tip), ws = tip - 430;
            int dy = delante ? 0 : -10;                       // el de atras se ve un poco mas alto (perspectiva)
            Color sop = delante ? Soporte : C(0xFFE0D3AC), sopB = delante ? SoporteOsc : C(0xFFA08A55);
            string jBandaTop = $"Math.round({YB} - {N(K / 2)} * {JH} - {N(K / 2)} * {JAE} - {N(K * 6)}) + {dy}";
            string jBandaAlto = $"Math.round({N(K)} * {JAE} + {N(K * 12)})";

            if (!delante)
            {
                // cabezal B: columna gruesa con el cabezal arriba (al fondo a la izquierda en el video)
                RectE(Px(tip - 230), 530, Px(tip - 190), YB - K * 60, InoxClaro, InoxOsc);
                RectE(Px(tip - 250), 506, Px(tip - 170), 534, Inox, InoxOsc, 2);
                RectE(Px(tip - 232), 492, Px(tip - 188), 508, C(0xFF37474F), Negro);              // motor
                RectE(Px(tip - 190), 600, Px(tip - 120), 612, Inox, InoxOsc);                     // brazo
                RectE(Px(tip - 132), 612, Px(tip - 120), 690, Inox, InoxOsc);
                RectE(Px(tip - 440), 682, Px(tip + 10), 692, Inox, InoxOsc);                      // placa del cabezal
            }
            else
            {
                // cabezal A: dos columnas con collarines negros y la placa de arriba (en primer plano)
                foreach (double x in new[] { tip - 400, tip - 330 })
                {
                    RectE(Px(x) - 4, 640, Px(x) + 4, YB - K * 60, InoxClaro, InoxOsc);
                    RectE(Px(x) - 6, 690, Px(x) + 6, 698, Negro);
                    RectE(Px(x) - 6, 770, Px(x) + 6, 778, Negro);
                }
                RectE(Px(tip - 440), 630, Px(tip - 150), 642, Inox, InoxOsc, 2);                   // placa superior
                RectE(Px(tip - 300), 612, Px(tip - 250), 630, C(0xFF37474F), Negro);               // motor paso a paso
                var mot = Rect((int)Px(tip - 296), 616, 8, 6, C(0xFF455A64));
                Din(mot, "BackColor", $"return {T($"Y_Cab{c}")} ? 0xFF76FF03 : 0xFF455A64;");
                RectE(Px(tip - 150), 636, Px(tip + 40), 644, Inox, InoxOsc);                       // escuadra hacia la pala
                RectE(Px(tip + 30), 636, Px(tip + 40), 690, Inox, InoxOsc);
            }

            // banda (soporte amarillento) con las etiquetas avanzando hacia la pala
            var banda = Rect((int)Px(ws), 0, (int)(K * 430), 10, sop, sopB);
            Din(banda, "Top", $"return {jBandaTop};");
            Din(banda, "Height", $"return {jBandaAlto};");
            EtiquetasBanda(c, tip, ws, dy, delante ? EtqColor : C(0xFFF3F1EA), EtqBorde);
            // rodillos verticales de guia
            foreach (double x in new[] { ws, tip - 160 })
                RectE(Px(x) - 4, 700 + dy, Px(x) + 4, 790 + dy, InoxMedio, InoxOsc);
            // sensor de hueco (horquilla) sobre el borde de la banda
            var fork = Rect((int)Px(tip - 160) + 6, 0, 10, 14, C(0xFF263238), Negro);
            Din(fork, "Top", $"return {jBandaTop} - 8;");
            var lg = Rect((int)Px(tip - 160) + 8, 0, 6, 4, C(0xFF455A64));
            Din(lg, "Top", $"return {jBandaTop} - 6;");
            Din(lg, "BackColor", $"return {T($"B_Gap{c}")} ? 0xFF00E5FF : 0xFF455A64;");
            // pala de despegue y cepillo negro
            RectE(xt - K * 34, 694 + dy, xt, 790 + dy, C(0xFFB0BEC5), C(0xFF607D8B));
            RectE(xt - 2, 692 + dy, xt + 1, 792 + dy, C(0xFF455A64));
            RectE(xt + 2, 688 + dy, xt + K * 28, 794 + dy, Negro, Negro);
            // etiqueta colgando de la pala (sin garrafa delante)
            var colg = Rect((int)xt + 2, 0, 1, 10, EtqColor, Rojo);
            Din(colg, "Top", $"return Math.round({YB} - {N(K / 2)} * {JH} - {N(K / 2)} * {JAE}) + {dy + 6};");
            Din(colg, "Height", $"return Math.max(1, Math.round({N(K)} * {JAE}));");
            Din(colg, "Width", $"return Math.max(1, Math.round({N(K)} * {T($"S_{c}_Disp")}));");
            Din(colg, "Visible", $"return {T($"S_{c}_Colg")} && {T($"S_{c}_Disp")} > 3;");
            // fotocelula de producto (abajo, junto a la guia) y verificacion despues del cepillo
            double xp = Px(tip - DistSensor), xv = Px(tip + DistVerif);
            RectE(xp - 5, YB - K * 42 + 2 + dy, xp + 5, YB - K * 42 + 18 + dy, Sensor, Negro);
            LedMini(xp - 3, YB - K * 42 + 4 + dy, $"B_Prod{c}", 0xFFFFC400, 6);
            RectE(xv - 1, 746 + dy, xv + 1, YB - K * 50, InoxOsc);
            RectE(xv - 5, 728 + dy, xv + 5, 746 + dy, C(0xFF6A1B9A), Negro);
            LedMini(xv - 3, 731 + dy, $"B_Verif{c}", 0xFF76FF03, 6);
            if (delante)
            {
                // pomo negro del soporte de la pala (primer plano del video)
                RectE(xt + K * 120 - 8, 760, xt + K * 120 + 8, 784, Negro);
                RectE(xt + K * 120 - 2, 784, xt + K * 120 + 2, YB + 30, Inox, InoxOsc);
                RectE(xt + K * 120 - 22, 768, xt + K * 120 - 8, 772, InoxMedio, InoxOsc);
            }
            // rotulo del cabezal
            var ins = Rect((int)Px(ws) - 2, 0, 24, 22, Acento, Blanco, 2);
            Din(ins, "Top", $"return {jBandaTop} - 26;");
            Din(ins, "BackColor", $"const e = {T($"E_Est{c}")}; return e === 9 ? 0xFFC62828 : (e === 1 || e === 2 ? 0xFF2E7D32 : (e === 3 ? 0xFF90A4AE : 0xFF0288D1));");
            var insT = Txt((int)Px(ws) - 2, 0, 24, 22, c, 13, Blanco, true);
            Din(insT, "Top", $"return {jBandaTop} - 26;");
        }

        // -------------------------------------------------------------- paneles de estado
        static string JsEstCab(string c) =>
            $"const e = Tags(\"E_Est{c}\").Read(); if (e === 9) return 'FALLO'; if (e === 1) return 'ETIQUETANDO';" +
            " if (e === 2) return 'AVANCE MANUAL'; if (e === 3) return 'DESHABILITADO'; return 'esperando garrafa';";

        void CabezalPanel(int x, int y, int h)
        {
            string c = h == 1 ? "A" : "B";
            Rect(x, y, 330, 206, Panel, Borde);
            var ins = Rect(x + 10, y + 10, 30, 30, Acento, Blanco, 2);
            Din(ins, "BackColor", $"const e = {T($"E_Est{c}")}; return e === 9 ? 0xFFC62828 : (e === 1 || e === 2 ? 0xFF2E7D32 : (e === 3 ? 0xFF90A4AE : 0xFF0288D1));");
            Txt(x + 10, y + 10, 30, 30, c, 16, Blanco, true);
            Txt(x + 48, y + 6, 270, 20, h == 1 ? "CABEZAL A · lado operario" : "CABEZAL B · lado opuesto", 13);
            var est = Txt(x + 48, y + 24, 270, 20, "", 12, TextoSuave);
            Din(est, "Text", JsEstCab(c));
            Din(est, "ForeColor", $"const e = {T($"E_Est{c}")}; return e === 9 ? 0xFFC62828 : (e === 1 || e === 2 ? 0xFF2E7D32 : 0xFF5F6F7C);");

            Led(x + 10, y + 48, $"B_Prod{c}", "fotocélula", 0xFFFFC400, 108);
            Led(x + 118, y + 48, $"B_Gap{c}", "hueco", 0xFF00B8D4, 90);
            Led(x + 208, y + 48, $"Y_Cab{c}", "motor", 0xFF43A047, 110);
            Led(x + 10, y + 70, $"B_Verif{c}", "etiqueta OK", 0xFF76FF03, 108);
            Led(x + 118, y + 70, $"B_BobBaja{c}", "bobina baja", 0xFFEF6C00, 120);

            Txt(x + 10, y + 96, 120, 18, "Bobina", 11, TextoSuave);
            Rect(x + 70, y + 98, 170, 14, Pista, Borde);
            var bar = Rect(x + 70, y + 98, 1, 14, Verde);
            Din(bar, "Width", $"return Math.max(1, Math.round(170 * Math.min(1, {T($"S_{c}_Bobina")} / Math.max(1, {T("Par_EtqPorBobina")}))));");
            Din(bar, "BackColor", $"return {T($"B_BobBaja{c}")} ? 0xFFEF6C00 : 0xFF2E7D32;");
            Io(x + 246, y + 94, 74, 22, $"S_{c}_Bobina", null, false, 13, Texto, true);

            Txt(x + 10, y + 120, 110, 18, "Etiquetas", 11, TextoSuave);
            Io(x + 10, y + 136, 90, 24, $"E_Etq{c}", null, false, 16);
            Txt(x + 110, y + 120, 110, 18, "Sin etiqueta", 11, TextoSuave);
            Io(x + 110, y + 136, 90, 24, $"E_Faltas{c}", null, false, 16, Rojo);
            Txt(x + 210, y + 120, 110, 18, "Caídas al suelo", 11, TextoSuave);
            Io(x + 210, y + 136, 90, 24, $"S_{c}_Perd", null, false, 16, Ambar);

            Btn(x + 10, y + 168, 150, 30, "Cambiar bobina", Pulso($"Cmd_CambioBob{c}"), Boton, 12);
            Txt(x + 168, y + 172, 70, 22, "en cola", 11, TextoSuave);
            Io(x + 230, y + 170, 40, 26, $"E_Cola{c}", null, false, 14);
        }

        void Produccion(int x, int y)
        {
            Rect(x, y, 330, 132, Panel, Borde);
            Txt(x + 10, y + 6, 300, 20, "PRODUCCIÓN", 13);
            Txt(x + 10, y + 30, 150, 18, "Consigna cinta", 11, TextoSuave);
            Io(x + 150, y + 28, 70, 22, "Par_VelCinta", "{F1}", false, 13, Texto, true);
            Txt(x + 224, y + 30, 60, 18, "m/min", 11, TextoSuave);
            Txt(x + 10, y + 52, 150, 18, "Garrafas en máquina", 11, TextoSuave);
            Io(x + 150, y + 50, 70, 22, "S_Num", null, false, 13, Texto, true);
            Txt(x + 10, y + 74, 150, 18, "Entregadas (salida)", 11, TextoSuave);
            Io(x + 150, y + 72, 70, 22, "S_Salidas", null, false, 13, Texto, true);
            Led(x + 10, y + 100, "B_SalidaLlena", "salida llena", 0xFFEF6C00, 130);
            Led(x + 150, y + 100, "Cmd_Alimentacion", "entrada de garrafas", 0xFF00838F, 180);
        }

        void Fallos(int x, int y)
        {
            Rect(x, y, 330, 258, Panel, Borde);
            Txt(x + 10, y + 4, 300, 20, "FALLOS Y AVISOS", 13);
            for (int n = 0; n < TextoFallo.Length; n++)
            {
                int yy = y + 26 + n * 18;
                var l = Rect(x + 10, yy + 3, 12, 12, Apagado, Borde);
                Din(l, "BackColor", $"return {T($"E_Fallo{n}")} ? 0xFFC62828 : 0xFFE3E8EC;");
                var t = Txt(x + 28, yy, 296, 18, TextoFallo[n], 10, TextoSuave);
                Din(t, "ForeColor", $"return {T($"E_Fallo{n}")} ? 0xFFC62828 : 0xFF90A4AE;");
            }
            for (int n = 0; n < TextoAviso.Length; n++)
            {
                int yy = y + 26 + (TextoFallo.Length + n) * 18 + 4;
                var l = Rect(x + 10, yy + 3, 12, 12, Apagado, Borde);
                Din(l, "BackColor", $"return {T($"E_Aviso{n}")} ? 0xFFEF6C00 : 0xFFE3E8EC;");
                var t = Txt(x + 28, yy, 296, 18, TextoAviso[n], 10, TextoSuave);
                Din(t, "ForeColor", $"return {T($"E_Aviso{n}")} ? 0xFFEF6C00 : 0xFF90A4AE;");
            }
        }

        // ------------------------------------------------------------- AJUSTES
        void PantallaAjustes()
        {
            NuevaPantalla(PantAjustes);
            Cabecera("Mando manual, formatos, parámetros, simulación de fallos y diagnóstico");

            // ---- columna 1: mando manual + formatos
            int x = 16, y = 122;
            Rect(x, y, 600, 460, Panel, Borde);
            Txt(x + 14, y + 8, 560, 22, "MANDO MANUAL", 14);
            var aviso = Txt(x + 14, y + 32, 570, 20, "Pasa a modo MANUAL (barra inferior) para usar estos mandos", 11, Ambar);
            Din(aviso, "Visible", $"return !{T("Cmd_Manual")};");
            BtnConmuta(x + 14, y + 60, 180, 64, "Cinta\n(jog)", "Cmd_JogCinta", 0xFF00838F, 15);
            Btn(x + 204, y + 60, 180, 64, "Sacar 1 etiqueta\ncabezal A", Pulso("Cmd_AvanceA"), C(0xFF1565C0), 13);
            Btn(x + 394, y + 60, 180, 64, "Sacar 1 etiqueta\ncabezal B", Pulso("Cmd_AvanceB"), C(0xFF1565C0), 13);
            Led(x + 14, y + 132, "Y_Cinta", "variador cinta", 0xFF43A047, 180);
            Led(x + 204, y + 132, "Y_CabA", "motor banda A", 0xFF43A047, 180);
            Led(x + 394, y + 132, "Y_CabB", "motor banda B", 0xFF43A047, 180);

            Txt(x + 14, y + 168, 560, 20, "Cabezales y bobinas", 12, TextoSuave);
            BtnConmuta(x + 14, y + 192, 180, 52, "Cabezal A\nhabilitado", "Cmd_HabA", 0xFF2E7D32, 13);
            BtnConmuta(x + 204, y + 192, 180, 52, "Cabezal B\nhabilitado", "Cmd_HabB", 0xFF2E7D32, 13);
            BtnConmuta(x + 394, y + 192, 180, 52, "Parar si falta\netiqueta", "Cmd_PararSiFalta", 0xFF6A1B9A, 13);
            Btn(x + 14, y + 252, 180, 52, "Bobina nueva A", Pulso("Cmd_CambioBobA"), Boton, 13);
            Btn(x + 204, y + 252, 180, 52, "Bobina nueva B", Pulso("Cmd_CambioBobB"), Boton, 13);
            Txt(x + 394, y + 252, 100, 24, "Quedan A", 11, TextoSuave);
            Io(x + 494, y + 252, 80, 24, "S_A_Bobina", null, false, 14, Texto, true);
            Txt(x + 394, y + 278, 100, 24, "Quedan B", 11, TextoSuave);
            Io(x + 494, y + 278, 80, 24, "S_B_Bobina", null, false, 14, Texto, true);

            Txt(x + 14, y + 318, 560, 20, "Formato (con la máquina parada)", 12, TextoSuave);
            for (int k = 1; k <= 3; k++)
            {
                int bx = x + 14 + (k - 1) * 190;
                var b = Btn(bx, y + 342, 180, 52, $"Formato {k}", $"Tags(\"Cmd_Formato\").Write({k});", Boton, 13);
                Din(b, "Text", $"return Tags(\"Par_Form{k}\").Read();");
                Din(b, "BackColor", $"return {T("Cmd_Formato")} === {k} ? 0xFF0288D1 : 0xFFDCE3EA;");
                Din(b, "ForeColor", $"return {T("Cmd_Formato")} === {k} ? 0xFFFFFFFF : 0xFF1E2A33;");
            }
            Btn(x + 14, y + 402, 270, 48, "Cargar formato seleccionado", Pulso("Cmd_CargarFormato"), Verde, 13);
            var act = Txt(x + 294, y + 402, 290, 48, "", 13, Texto);
            Din(act, "Text", $"return 'Activo: ' + {T("Par_NombreFormato")};");

            // ---- columna 1 abajo: contadores
            y = 592;
            Rect(x, y, 600, 356, Panel, Borde);
            Txt(x + 14, y + 8, 560, 22, "DIAGNÓSTICO", 14);
            var diag = new (string rot, string tag, string fmt)[]
            {
                ("Encoder de la cinta (0,1 mm)", "S_Enc", null), ("Velocidad real de la cinta (m/min)", "S_VelMin", "{F2}"),
                ("Consigna variador (m/min)", "Y_VelCinta", "{F1}"), ("Velocidad banda A (mm/s)", "Y_VelCabA", "{F1}"),
                ("Velocidad banda B (mm/s)", "Y_VelCabB", "{F1}"), ("Etiquetas pegadas A / B", "S_A_Peg", null),
                ("Disparos perdidos A (cabezal ocupado)", "E_SaltA", null), ("Disparos perdidos B (cabezal ocupado)", "E_SaltB", null),
                ("Etiquetas caídas A", "S_A_Perd", null), ("Etiquetas caídas B", "S_B_Perd", null),
                ("Garrafas en la máquina", "S_Num", null),
            };
            for (int i = 0; i < diag.Length; i++)
            {
                int yy = y + 38 + i * 25;
                Txt(x + 14, yy, 380, 24, diag[i].rot, 12, TextoSuave);
                Io(x + 400, yy, 120, 24, diag[i].tag, diag[i].fmt, false, 13, Texto, true);
            }
            Io(x + 520, y + 38 + 5 * 25, 70, 24, "S_B_Peg", null, false, 13, Texto, true);
            Btn(x + 14, y + 38 + 11 * 25 + 4, 220, 34, "Poner contadores a 0", Pulso("Cmd_ResetCont"), Boton, 12);

            // ---- columna 2: parametros
            x = 632; y = 122;
            Rect(x, y, 640, 826, Panel, Borde);
            Txt(x + 14, y + 8, 600, 22, "PARÁMETROS DEL FORMATO Y DE LA MÁQUINA", 14);
            for (int i = 0; i < Parametros.Length; i++)
            {
                var p = Parametros[i];
                int yy = y + 44 + i * 44;
                Txt(x + 14, yy, 380, 36, p.rotulo, 13, TextoSuave);
                Io(x + 400, yy + 2, 140, 34, p.tag, p.tipo == "Real" ? "{F1}" : null, true, 16, Texto, true);
                Txt(x + 548, yy, 80, 36, p.unidad, 12, TextoSuave);
            }
            Txt(x + 14, y + 44 + Parametros.Length * 44 + 4, 610, 36,
                "Los valores del formato se cargan desde la receta; aquí se pueden retocar en marcha.", 11, TextoSuave);

            // ---- columna 3: simulacion de fallos
            x = 1288; y = 122;
            Rect(x, y, 616, 826, Panel, Borde);
            Txt(x + 14, y + 8, 580, 22, "SIMULACIÓN · INYECCIÓN DE FALLOS", 14);
            Txt(x + 14, y + 32, 580, 20, "Para probar la reacción del control. Reset en la barra inferior.", 11, TextoSuave);
            BtnConmuta(x + 14, y + 62, 285, 64, "Romper banda A", "Sim_RoturaA", 0xFFC62828, 15);
            BtnConmuta(x + 315, y + 62, 285, 64, "Romper banda B", "Sim_RoturaB", 0xFFC62828, 15);
            Txt(x + 14, y + 132, 580, 20, "Se reenhebra con el botón «Bobina nueva».", 11, TextoSuave);
            Txt(x + 14, y + 162, 300, 34, "Etiquetas A que no pegan", 13, TextoSuave);
            Io(x + 330, y + 162, 120, 34, "Sim_DespegueA", "{F1}", true, 16, Texto, true);
            Txt(x + 458, y + 162, 40, 34, "%", 13, TextoSuave);
            Txt(x + 14, y + 204, 300, 34, "Etiquetas B que no pegan", 13, TextoSuave);
            Io(x + 330, y + 204, 120, 34, "Sim_DespegueB", "{F1}", true, 16, Texto, true);
            Txt(x + 458, y + 204, 40, 34, "%", 13, TextoSuave);
            Btn(x + 14, y + 256, 285, 64, "Atascar la próxima\ngarrafa en la entrada", Pulso("Sim_Atasco"), C(0xFFAD1457), 13);
            BtnConmuta(x + 315, y + 256, 285, 64, "Máquina siguiente llena", "Sim_SalidaBloq", 0xFFEF6C00, 14);
            BtnConmuta(x + 14, y + 330, 285, 64, "Disparo del variador", "Sim_FalloVariador", 0xFFC62828, 14);
            Btn(x + 315, y + 330, 140, 64, "Bobina A\ncasi vacía", "Tags(\"S_A_Bobina\").Write(25);", Boton, 12);
            Btn(x + 460, y + 330, 140, 64, "Bobina B\ncasi vacía", "Tags(\"S_B_Bobina\").Write(25);", Boton, 12);

            Txt(x + 14, y + 414, 580, 22, "Cómo funciona", 13);
            string[] ayuda =
            {
                "· La fotocélula de cada cabezal ve el frontal de la garrafa y guarda",
                "  la cota de encoder a la que tiene que salir la etiqueta.",
                "· Al llegar a esa cota la banda sale engranada al encoder de la cinta",
                "  hasta que la horquilla ve el hueco entre etiquetas.",
                "· El sensor de verificación comprueba la etiqueta tras el cepillo.",
                "· Sin hueco en 1,6 pasos de etiqueta = banda rota;",
                "  hueco continuo = bobina agotada.",
                "· Si la cinta para, la banda para con ella: la etiqueta a medias",
                "  termina al volver a arrancar.",
            };
            for (int i = 0; i < ayuda.Length; i++) Txt(x + 14, y + 440 + i * 22, 590, 22, ayuda[i], 11, TextoSuave);

            BarraInferior(PantAjustes);
        }
    }
}
