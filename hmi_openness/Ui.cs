using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using Siemens.Engineering;

namespace EstuchadoraHmi
{
    /// Ayudas por reflexion para la API de WinCC Unified (los nombres exactos cambian entre versiones).
    /// Lo aprendido en los gemelos anteriores (V20):
    ///  - textos: <body><p>texto</p></body> dentro de MultilingualText.Items
    ///  - botones: evento Tapped (no Down); ChangeScreen(pantalla, ".")
    ///  - HmiCircle se coloca con CenterX/CenterY
    ///  - IOField de enteros sin formato ({F0} no lo acepta V20)
    ///  - los tags se reutilizan por nombre (borrar y crear deja datapoints duplicados en runtime)
    internal static class Ui
    {
        public static int Avisos;
        static readonly HashSet<string> _unicos = new HashSet<string>();
        public static readonly List<string> Pendientes = new List<string>();

        public static void Aviso(string msg)
        {
            Avisos++;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("  AVISO: " + msg);
            Console.ResetColor();
        }

        public static void AvisoUnico(string msg)
        {
            if (_unicos.Add(msg)) Aviso(msg);
        }

        public static void Pendiente(string msg)
        {
            if (!Pendientes.Contains(msg)) Pendientes.Add(msg);
        }

        public static Exception Raiz(Exception ex)
        {
            while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            return ex;
        }

        // ------------------------------------------------------------ tipos por nombre corto
        static readonly Dictionary<string, Type> _tipos = new Dictionary<string, Type>();
        public static Type Tipo(string nombreCorto)
        {
            Type t;
            if (_tipos.TryGetValue(nombreCorto, out t)) return t;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (!asm.FullName.StartsWith("Siemens.Engineering")) continue;
                Type[] tipos;
                try { tipos = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { tipos = e.Types.Where(x => x != null).ToArray(); }
                foreach (var x in tipos)
                    if (x.Name == nombreCorto && x.IsPublic) { _tipos[nombreCorto] = x; return x; }
            }
            _tipos[nombreCorto] = null;
            return null;
        }

        // ------------------------------------------------------------ propiedades
        public static object Prop(object obj, string nombre)
        {
            if (obj == null) return null;
            var p = obj.GetType().GetProperty(nombre);
            if (p != null) return p.GetValue(obj);
            var eo = obj as IEngineeringObject;
            if (eo != null) { try { return eo.GetAttribute(nombre); } catch { } }
            return null;
        }

        static object Convertir(object valor, Type destino)
        {
            if (valor == null) return null;
            if (destino.IsInstanceOfType(valor)) return valor;
            if (destino.IsEnum) return Enum.Parse(destino, valor.ToString(), true);
            if (destino == typeof(Color) && valor is uint) return Color.FromArgb(unchecked((int)(uint)valor));
            if (destino == typeof(uint) && valor is Color) return unchecked((uint)((Color)valor).ToArgb());
            return Convert.ChangeType(valor, Nullable.GetUnderlyingType(destino) ?? destino, System.Globalization.CultureInfo.InvariantCulture);
        }

        /// Asigna una propiedad (o atributo). Avisa una sola vez por tipo+propiedad si no existe.
        public static bool Set(object obj, string nombre, object valor)
        {
            if (obj == null) return false;
            try
            {
                var p = obj.GetType().GetProperty(nombre);
                if (p != null && p.CanWrite) { p.SetValue(obj, Convertir(valor, p.PropertyType)); return true; }
                var eo = obj as IEngineeringObject;
                if (eo != null) { eo.SetAttribute(nombre, valor); return true; }
            }
            catch (Exception ex)
            {
                AvisoUnico(obj.GetType().Name + "." + nombre + ": " + Raiz(ex).Message.Split('\n')[0].Trim());
                return false;
            }
            AvisoUnico(obj.GetType().Name + "." + nombre + ": no existe");
            return false;
        }

        /// Prueba varios nombres sin avisar; devuelve el que ha funcionado (o null).
        public static string SetSilencioso(object obj, object valor, params string[] nombres)
        {
            if (obj == null) return null;
            foreach (var n in nombres)
            {
                try
                {
                    var p = obj.GetType().GetProperty(n);
                    if (p != null && p.CanWrite) { p.SetValue(obj, Convertir(valor, p.PropertyType)); return n; }
                    var eo = obj as IEngineeringObject;
                    if (eo != null && p == null) { eo.SetAttribute(n, valor); return n; }
                }
                catch { }
            }
            return null;
        }

        /// Enumerados: prueba los valores en orden (los nombres cambian entre versiones).
        public static void SetEnum(object obj, string nombre, params string[] valores)
        {
            var p = obj == null ? null : obj.GetType().GetProperty(nombre);
            if (p == null || !p.PropertyType.IsEnum) { AvisoUnico((obj == null ? "?" : obj.GetType().Name) + "." + nombre + ": no es enumerado"); return; }
            foreach (var v in valores)
            {
                try { p.SetValue(obj, Enum.Parse(p.PropertyType, v, true)); return; }
                catch { }
            }
            AvisoUnico(obj.GetType().Name + "." + nombre + ": ninguno de [" + string.Join(", ", valores) + "] (" +
                       string.Join(", ", Enum.GetNames(p.PropertyType)) + ")");
        }

        /// Texto multilingue: Items[0].Text = <body><p>...</p></body>
        public static void Texto(object obj, string prop, string texto)
        {
            var ml = Prop(obj, prop);
            var items = Prop(ml, "Items") as IEnumerable;
            string html = "<body><p>" + System.Security.SecurityElement.Escape(texto) + "</p></body>";
            if (items != null)
            {
                int n = 0;
                foreach (var it in items) { Set(it, "Text", html); n++; }
                if (n > 0) return;
            }
            if (ml is string || ml == null) { SetSilencioso(obj, texto, prop); return; }
            AvisoUnico(obj.GetType().Name + "." + prop + ": no se puede poner el texto");
        }

        // ------------------------------------------------------------ colecciones
        public static object Buscar(object coleccion, string nombre)
        {
            var en = Prop(coleccion, "Items") as IEnumerable ?? coleccion as IEnumerable;
            var find = coleccion == null ? null : coleccion.GetType().GetMethod("Find", new[] { typeof(string) });
            if (find != null) { try { return find.Invoke(coleccion, new object[] { nombre }); } catch { } }
            if (en == null) return null;
            foreach (var x in en) if ((Prop(x, "Name") as string) == nombre) return x;
            return null;
        }

        public static void Borrar(object coleccion, string nombre)
        {
            var x = Buscar(coleccion, nombre);
            if (x == null) return;
            try { x.GetType().GetMethod("Delete", Type.EmptyTypes).Invoke(x, null); }
            catch (Exception ex) { Aviso("No se puede borrar " + nombre + ": " + Raiz(ex).Message); }
        }

        /// Create(string) no generico (pantallas, tablas...)
        public static object Crear2(object coleccion, string nombre)
        {
            var m = coleccion.GetType().GetMethods()
                .FirstOrDefault(x => x.Name == "Create" && !x.IsGenericMethod &&
                                     x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(string));
            if (m == null) throw new InvalidOperationException(coleccion.GetType().Name + " no tiene Create(string)");
            return m.Invoke(coleccion, new object[] { nombre });
        }

        /// Create<T>(string) generico de ScreenItems con T por nombre corto (HmiRectangle, HmiButton...)
        public static object Crear(object coleccion, string tipo, string nombre)
        {
            var t = Tipo(tipo);
            if (t == null) throw new InvalidOperationException("No encuentro el tipo " + tipo + " en Siemens.Engineering");
            var m = coleccion.GetType().GetMethods()
                .FirstOrDefault(x => x.Name == "Create" && x.IsGenericMethodDefinition && x.GetParameters().Length == 1);
            if (m == null) throw new InvalidOperationException(coleccion.GetType().Name + " no tiene Create<T>(string)");
            return m.MakeGenericMethod(t).Invoke(coleccion, new object[] { nombre });
        }

        // ------------------------------------------------------------ dinamizaciones y eventos
        static object CrearDin(object item, string tipoDin, string prop)
        {
            var dins = Prop(item, "Dynamizations");
            if (dins == null) { AvisoUnico(item.GetType().Name + ": sin Dynamizations"); return null; }
            var t = Tipo(tipoDin);
            var m = dins.GetType().GetMethods().FirstOrDefault(x => x.Name == "Create" && x.IsGenericMethodDefinition);
            if (t == null || m == null) { AvisoUnico("No se puede crear " + tipoDin); return null; }
            try
            {
                var viejo = Buscar(dins, prop);
                if (viejo != null) viejo.GetType().GetMethod("Delete", Type.EmptyTypes).Invoke(viejo, null);
            }
            catch { }
            try { return m.MakeGenericMethod(t).Invoke(dins, new object[] { prop }); }
            catch (Exception ex)
            {
                AvisoUnico(item.GetType().Name + "." + prop + " (" + tipoDin + "): " + Raiz(ex).Message.Split('\n')[0].Trim());
                return null;
            }
        }

        /// Propiedad enlazada a un tag (ProcessValue de un IOField, propiedad de un CWC...)
        public static bool TagDin(object item, string prop, string tag)
        {
            var d = CrearDin(item, "TagDynamization", prop);
            if (d == null) return false;
            return Set(d, "Tag", tag);
        }

        /// Dinamizacion por script JS con disparo por los tags indicados
        public static void ScriptDin(object item, string prop, string js, params string[] tags)
        {
            var d = CrearDin(item, "ScriptDynamization", prop);
            if (d == null) return;
            Set(Prop(d, "Script") ?? d, "ScriptCode", js);
            var trig = Prop(d, "Trigger");
            if (trig == null) return;
            if (tags != null && tags.Length > 0)
            {
                SetEnum(trig, "Type", "Tags");
                // V20: Trigger.Tags devuelve una copia; hay que ASIGNAR la lista entera (anadir a la copia no hace nada
                // y la dinamizacion queda con "The configured tag is invalid").
                var p = trig.GetType().GetProperty("Tags");
                bool ok = false;
                if (p != null && p.CanWrite)
                {
                    try
                    {
                        object lista;
                        if (p.PropertyType.IsArray) lista = tags.ToArray();
                        else if (p.PropertyType.IsInterface || p.PropertyType.IsAbstract) lista = tags.ToList();
                        else
                        {
                            lista = Activator.CreateInstance(p.PropertyType);
                            var add = p.PropertyType.GetMethod("Add", new[] { typeof(string) });
                            foreach (var t in tags) add.Invoke(lista, new object[] { t });
                        }
                        p.SetValue(trig, lista);
                        ok = true;
                    }
                    catch (Exception ex) { AvisoUnico("Trigger.Tags: " + Raiz(ex).Message.Split('\n')[0]); }
                }
                else if (trig is IEngineeringObject)
                {
                    try { ((IEngineeringObject)trig).SetAttribute("Tags", tags.ToList()); ok = true; } catch { }
                }
                // comprobar; si no ha quedado ningun tag, disparo ciclico (funciona siempre)
                var leidos = Prop(trig, "Tags") as IEnumerable;
                int n = 0;
                if (leidos != null) foreach (var x in leidos) n++;
                if (!ok || n == 0)
                {
                    AvisoUnico("Trigger por tags no aplicable: uso disparo ciclico 250 ms");
                    SetEnum(trig, "Type", "T250ms", "T1s", "Cyclic");
                }
                return;
            }
            else SetEnum(trig, "Type", "T250ms", "T1s", "Cyclic");
        }

        /// Evento Tapped (V20) con script JS
        public static void Evento(object item, string js, string evento = "Tapped")
        {
            var ehs = Prop(item, "EventHandlers");
            if (ehs == null) { AvisoUnico(item.GetType().Name + ": sin EventHandlers"); return; }
            var m = ehs.GetType().GetMethods().FirstOrDefault(x => x.Name == "Create" && x.GetParameters().Length == 1 &&
                                                                   x.GetParameters()[0].ParameterType.IsEnum);
            if (m == null) { AvisoUnico("EventHandlers.Create(enum) no existe"); return; }
            var tEnum = m.GetParameters()[0].ParameterType;
            object h;
            try { h = m.Invoke(ehs, new[] { Enum.Parse(tEnum, evento, true) }); }
            catch (Exception ex) { AvisoUnico("Evento " + evento + ": " + Raiz(ex).Message.Split('\n')[0]); return; }
            Set(Prop(h, "Script") ?? h, "ScriptCode", js);
        }

        // ------------------------------------------------------------ diagnostico
        public static void VolcarPropiedades(object obj, string fichero = null)
        {
            if (obj == null) return;
            fichero = fichero ?? ("propiedades_" + obj.GetType().Name + ".txt");
            using (var w = new StreamWriter(fichero))
            {
                w.WriteLine(obj.GetType().FullName);
                foreach (var p in obj.GetType().GetProperties().OrderBy(x => x.Name))
                {
                    string v;
                    try { v = Convert.ToString(p.GetValue(obj)); } catch (Exception ex) { v = "<" + Raiz(ex).GetType().Name + ">"; }
                    w.WriteLine("  {0} : {1} = {2}", p.Name, p.PropertyType.Name, v);
                    if (p.PropertyType.IsEnum) w.WriteLine("      [" + string.Join(", ", Enum.GetNames(p.PropertyType)) + "]");
                }
            }
            Console.WriteLine("  volcado " + fichero);
        }
    }
}
