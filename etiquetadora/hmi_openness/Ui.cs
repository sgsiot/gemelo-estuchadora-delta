// Ayudantes de Openness para WinCC Unified.
// Todo lo especifico de Unified se resuelve por reflexion (nombre de tipo, nombre de
// propiedad), asi un cambio de namespace entre versiones de TIA no rompe la compilacion
// y una propiedad no soportada solo genera un aviso en consola.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using Siemens.Engineering;

namespace EtiquetadoraHmi
{
    internal static class Ui
    {
        public static int Avisos;
        static readonly Dictionary<string, Type> _tipos = new Dictionary<string, Type>();

        // ------------------------------------------------------------------ tipos
        public static Type T(string nombre)
        {
            if (_tipos.TryGetValue(nombre, out var t)) return t;
            CargarEnsamblados();
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()
                         .Where(a => a.GetName().Name.StartsWith("Siemens.Engineering")))
            {
                Type[] tipos;
                try { tipos = asm.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { tipos = ex.Types.Where(x => x != null).ToArray(); }
                // preferimos los tipos del namespace HmiUnified
                var hit = tipos.Where(x => x.Name == nombre)
                               .OrderByDescending(x => (x.Namespace ?? "").Contains("HmiUnified"))
                               .FirstOrDefault();
                if (hit != null) { _tipos[nombre] = hit; return hit; }
            }
            throw new InvalidOperationException("Tipo Openness no encontrado: " + nombre);
        }

        static bool _cargados;
        static void CargarEnsamblados()
        {
            if (_cargados) return;
            _cargados = true;
            var dir = Path.GetDirectoryName(typeof(TiaPortal).Assembly.Location);
            if (dir == null) return;
            foreach (var f in Directory.GetFiles(dir, "Siemens.Engineering*.dll"))
                try { Assembly.LoadFrom(f); } catch { /* ignorar */ }
        }

        // ------------------------------------------------------------------ creacion
        /// composition.Create&lt;TipoNombre&gt;(arg)
        public static object Crear(object composition, string tipo, string arg)
        {
            var m = composition.GetType().GetMethods()
                .First(x => x.Name == "Create" && x.IsGenericMethodDefinition && x.GetParameters().Length == 1);
            return m.MakeGenericMethod(T(tipo)).Invoke(composition, new object[] { arg });
        }

        /// composition.Create(nombre)  (pantallas, tablas de tags)
        public static object Crear2(object composition, string nombre)
        {
            var m = composition.GetType().GetMethods()
                .First(x => x.Name == "Create" && !x.IsGenericMethodDefinition
                            && x.GetParameters().Length == 1 && x.GetParameters()[0].ParameterType == typeof(string));
            return m.Invoke(composition, new object[] { nombre });
        }

        /// Tags.Create(nombre, tabla) o, si no existe esa sobrecarga, Create(nombre) + TagTable
        public static object CrearTag(object tags, string nombre, string tabla)
        {
            var creates = tags.GetType().GetMethods().Where(x => x.Name == "Create" && !x.IsGenericMethodDefinition).ToList();
            var m2 = creates.FirstOrDefault(x => x.GetParameters().Length == 2
                                                 && x.GetParameters().All(p => p.ParameterType == typeof(string)));
            if (m2 != null) return m2.Invoke(tags, new object[] { nombre, tabla });
            var t = creates.First(x => x.GetParameters().Length == 1).Invoke(tags, new object[] { nombre });
            Set(t, "TagTable", tabla);
            return t;
        }

        public static object Prop(object obj, string nombre)
        {
            if (obj == null) return null;
            var p = obj.GetType().GetProperty(nombre);
            if (p != null) return p.GetValue(obj);
            if (obj is IEngineeringObject eo) return eo.GetAttribute(nombre);
            return null;
        }

        /// Asigna una propiedad convirtiendo tipo (enum por nombre, numericos, Color).
        public static void Set(object obj, string nombre, object valor)
        {
            if (obj == null) return;
            try
            {
                var p = obj.GetType().GetProperty(nombre);
                if (p != null && p.CanWrite)
                {
                    p.SetValue(obj, Convertir(valor, p.PropertyType));
                    return;
                }
                if (obj is IEngineeringObject eo)
                {
                    eo.SetAttribute(nombre, valor);
                    return;
                }
                Aviso($"{obj.GetType().Name}.{nombre} no existe");
            }
            catch (Exception ex) { Aviso($"{obj.GetType().Name}.{nombre}: {Raiz(ex).Message}"); }
        }

        static object Convertir(object v, Type destino)
        {
            if (v == null) return null;
            if (destino.IsInstanceOfType(v)) return v;
            if (destino.IsEnum) return Enum.Parse(destino, v.ToString(), true);
            if (destino == typeof(Color) && v is int argb) return Color.FromArgb(argb);
            var u = Nullable.GetUnderlyingType(destino);
            if (u != null) return Convertir(v, u);
            return Convert.ChangeType(v, destino);
        }

        /// Texto multilenguaje (Text, ToolTipText...) o string simple.
        public static void Texto(object obj, string prop, string valor)
        {
            try
            {
                var p = obj.GetType().GetProperty(prop);
                if (p == null) { Aviso($"{obj.GetType().Name}.{prop} no existe"); return; }
                if (p.PropertyType == typeof(string)) { p.SetValue(obj, valor); return; }
                var ml = p.GetValue(obj);
                var items = Prop(ml, "Items") as IEnumerable;
                if (items == null) { Aviso($"{prop}: sin Items"); return; }
                // Unified exige texto formateado: <body><p>...</p></body>
                var esc = System.Security.SecurityElement.Escape(valor);
                foreach (var it in items)
                {
                    var pt = it.GetType().GetProperty("Text");
                    try { pt.SetValue(it, "<body><p>" + esc + "</p></body>"); }
                    catch { pt.SetValue(it, valor); }
                }
            }
            catch (Exception ex) { Aviso($"Texto {prop} '{valor}': {Raiz(ex).Message}"); }
        }

        /// Prueba varios valores de enum (cambian entre versiones) sin generar avisos repetidos.
        public static void SetEnum(object obj, string nombre, params string[] candidatos)
        {
            var p = obj?.GetType().GetProperty(nombre);
            if (p == null || !p.PropertyType.IsEnum) { AvisoUnico($"{obj?.GetType().Name}.{nombre} no existe"); return; }
            foreach (var c in candidatos)
                if (Enum.GetNames(p.PropertyType).Any(n => n.Equals(c, StringComparison.OrdinalIgnoreCase)))
                {
                    p.SetValue(obj, Enum.Parse(p.PropertyType, c, true));
                    return;
                }
            AvisoUnico($"{obj.GetType().Name}.{nombre}: valores posibles = {string.Join(", ", Enum.GetNames(p.PropertyType))}");
        }

        /// Asigna la primera propiedad que exista de la lista; si ninguna existe lo avisa una sola vez.
        public static void SetPrimera(object obj, object valor, params string[] nombres)
        {
            if (obj == null) return;
            foreach (var n in nombres)
            {
                var p = obj.GetType().GetProperty(n);
                if (p != null && p.CanWrite) { Set(obj, n, valor); return; }
            }
            AvisoUnico($"{obj.GetType().Name}: no existe ninguna de [{string.Join(", ", nombres)}]");
            VolcarPropiedades(obj);
        }

        /// Prueba varios nombres de propiedad/atributo sin avisar; devuelve el que ha funcionado (o null).
        public static string SetSilencioso(object obj, object valor, params string[] nombres)
        {
            foreach (var n in nombres)
            {
                try
                {
                    var p = obj.GetType().GetProperty(n);
                    if (p != null && p.CanWrite) { p.SetValue(obj, Convertir(valor, p.PropertyType)); return n; }
                    if (obj is IEngineeringObject eo) { eo.SetAttribute(n, valor); return n; }
                }
                catch { /* probar el siguiente */ }
            }
            return null;
        }

        static readonly HashSet<string> _unicos = new HashSet<string>();
        public static void AvisoUnico(string msg) { if (_unicos.Add(msg)) Aviso(msg); }

        static readonly HashSet<Type> _volcados = new HashSet<Type>();
        /// Escribe propiedades_<Tipo>.txt junto al exe para poder ajustar nombres.
        public static void VolcarPropiedades(object obj)
        {
            var t = obj.GetType();
            if (!_volcados.Add(t)) return;
            try
            {
                var lineas = t.GetProperties().OrderBy(p => p.Name)
                    .Select(p => $"{p.Name} : {p.PropertyType.Name}" +
                                 (p.PropertyType.IsEnum ? " = " + string.Join("|", Enum.GetNames(p.PropertyType)) : ""));
                var f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, $"propiedades_{t.Name}.txt");
                File.WriteAllLines(f, lineas);
                Console.WriteLine("  propiedades volcadas en " + f);
            }
            catch { /* solo diagnostico */ }
        }

        // ------------------------------------------------------------------ dinamizacion
        public static void TagDin(object item, string prop, string tag)
        {
            try
            {
                var din = Crear(Prop(item, "Dynamizations"), "TagDynamization", prop);
                Set(din, "Tag", tag);
            }
            catch (Exception ex) { Aviso($"TagDynamization {prop}->{tag}: {Raiz(ex).Message}"); }
        }

        /// Dinamizacion por script JS disparada por cambio de los tags indicados.
        public static void ScriptDin(object item, string prop, string codigo, params string[] tags)
        {
            try
            {
                var din = Crear(Prop(item, "Dynamizations"), "ScriptDynamization", prop);
                Set(din, "ScriptCode", codigo);
                var trig = Prop(din, "Trigger");
                if (trig != null && tags.Length > 0)
                {
                    Set(trig, "Type", "Tags");
                    Set(trig, "Tags", tags.ToList());
                }
            }
            catch (Exception ex) { Aviso($"ScriptDynamization {prop}: {Raiz(ex).Message}"); }
        }

        /// Evento de boton (Tapped por defecto) con script JS.
        public static void Evento(object item, string codigo, string tipoEnum = "HmiButtonEventType", string evento = "Tapped")
        {
            try
            {
                var handlers = Prop(item, "EventHandlers");
                var val = Enum.Parse(T(tipoEnum), evento, true);
                var create = handlers.GetType().GetMethods()
                    .First(m => m.Name == "Create" && m.GetParameters().Length == 1);
                var h = create.Invoke(handlers, new[] { val });
                Set(Prop(h, "Script"), "ScriptCode", codigo);
            }
            catch (Exception ex) { Aviso($"Evento {evento}: {Raiz(ex).Message}"); }
        }

        // ------------------------------------------------------------------ util
        public static Exception Raiz(Exception ex)
        {
            while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
            return ex;
        }

        public static void Aviso(string msg)
        {
            Avisos++;
            var c = Console.ForegroundColor;
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("  [aviso] " + msg);
            Console.ForegroundColor = c;
        }

        public static object Buscar(object composition, string nombre)
        {
            try
            {
                var find = composition.GetType().GetMethod("Find", new[] { typeof(string) });
                return find?.Invoke(composition, new object[] { nombre });
            }
            catch { return null; }
        }

        public static void Borrar(object composition, string nombre)
        {
            try
            {
                var find = composition.GetType().GetMethod("Find", new[] { typeof(string) });
                var obj = find?.Invoke(composition, new object[] { nombre });
                obj?.GetType().GetMethod("Delete", Type.EmptyTypes)?.Invoke(obj, null);
            }
            catch (Exception ex) { Aviso($"Borrar {nombre}: {Raiz(ex).Message}"); }
        }
    }
}
