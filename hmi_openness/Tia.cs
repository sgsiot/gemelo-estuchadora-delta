using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Siemens.Engineering;
using Siemens.Engineering.Compiler;
using Siemens.Engineering.HW;
using Siemens.Engineering.HW.Features;
using Siemens.Engineering.SW;
using Siemens.Engineering.SW.Blocks;
using Siemens.Engineering.SW.ExternalSources;

namespace EstuchadoraHmi
{
    internal static class Tia
    {
        /// Orden de importacion: tipos -> DB globales -> funciones -> simulacion -> control -> empaquetado -> OB1
        public static readonly string[] Fuentes =
        {
            "01_Tipos.udt", "02_Datos.db", "03_Funciones.scl", "04_Simulacion.scl",
            "05_Control.scl", "06_Empaquetado.scl", "07_Main.scl",
        };
        public static readonly string[] DbNecesarios = { "DB_Par", "DB_VisionIF", "DB_Hmi", "DB_Est" };

        public static TiaPortal Conectar()
        {
            var proc = TiaPortal.GetProcesses().FirstOrDefault();
            if (proc == null) throw new InvalidOperationException("No hay ningun TIA Portal abierto. Abre el proyecto y vuelve a lanzar.");
            Console.WriteLine("Conectando con TIA Portal (acepta el aviso de Openness en TIA)...");
            return proc.Attach();
        }

        // ------------------------------------------------------------ busqueda de PLC y HMI
        static IEnumerable<DeviceItem> Items(DeviceItemComposition c)
        {
            foreach (DeviceItem d in c)
            {
                yield return d;
                foreach (var x in Items(d.DeviceItems)) yield return x;
            }
        }

        static IEnumerable<Device> Dispositivos(Project p)
        {
            foreach (Device d in p.Devices) yield return d;
            foreach (var g in p.DeviceGroups) foreach (var d in Dispositivos(g)) yield return d;
        }

        static IEnumerable<Device> Dispositivos(DeviceUserGroup g)
        {
            foreach (Device d in g.Devices) yield return d;
            foreach (DeviceUserGroup s in g.Groups) foreach (var d in Dispositivos(s)) yield return d;
        }

        public static IEnumerable<object> Software(Project p)
        {
            foreach (var dev in Dispositivos(p))
                foreach (var it in Items(dev.DeviceItems))
                {
                    var sc = it.GetService<SoftwareContainer>();
                    if (sc != null && sc.Software != null) yield return sc.Software;
                }
        }

        public static PlcSoftware BuscarPlc(Project p, string nombre)
        {
            var plcs = Software(p).OfType<PlcSoftware>().ToList();
            if (plcs.Count == 0) throw new InvalidOperationException("El proyecto no tiene ningun PLC.");
            var plc = nombre == null ? null : plcs.FirstOrDefault(x => x.Name == nombre);
            if (plc == null && nombre != null) Ui.Aviso("No encuentro el PLC '" + nombre + "'; uso '" + plcs[0].Name + "'");
            return plc ?? plcs[0];
        }

        public static object BuscarHmi(Project p, string nombre)
        {
            var hmis = Software(p).Where(s => s.GetType().FullName.Contains("HmiUnified")).ToList();
            if (hmis.Count == 0) throw new InvalidOperationException("El proyecto no tiene ningun WinCC Unified (PC RT o panel).");
            var h = nombre == null ? null : hmis.FirstOrDefault(x => (Ui.Prop(x, "Name") as string) == nombre);
            if (h == null && nombre != null) Ui.Aviso("No encuentro la HMI '" + nombre + "'; uso '" + Ui.Prop(hmis[0], "Name") + "'");
            return h ?? hmis[0];
        }

        // ------------------------------------------------------------ fuentes externas
        public static void ImportarFuentes(PlcSoftware plc, string carpeta)
        {
            var grupo = plc.ExternalSourceGroup;
            foreach (var f in Fuentes)
            {
                var ruta = Path.Combine(carpeta, f);
                if (!File.Exists(ruta)) throw new FileNotFoundException("Falta la fuente " + ruta);
                var vieja = grupo.ExternalSources.Find(f);
                if (vieja != null) vieja.Delete();
                Console.Write("  " + f + " ... ");
                var src = grupo.ExternalSources.CreateFromFile(f, ruta);
                try
                {
                    Generar(src);
                    Console.WriteLine("ok");
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("ERROR");
                    Console.WriteLine("    " + Ui.Raiz(ex).Message);
                    Console.ResetColor();
                    throw new InvalidOperationException("No se pudo generar " + f + ". Revisa el mensaje y la fuente.");
                }
            }
        }

        static void Generar(PlcExternalSource src)
        {
            // V20: GenerateBlocksFromSource() o GenerateBlocksFromSource(GenerateBlockOption)
            var ms = src.GetType().GetMethods().Where(m => m.Name == "GenerateBlocksFromSource").ToList();
            var sin = ms.FirstOrDefault(m => m.GetParameters().Length == 0);
            if (sin != null) { sin.Invoke(src, null); return; }
            var con = ms.First(m => m.GetParameters().Length == 1);
            var t = con.GetParameters()[0].ParameterType;
            object op = t.IsEnum ? Enum.GetValues(t).GetValue(0) : null;
            if (t.IsEnum) foreach (var n in new[] { "KeepOnError", "None" })
                    if (Enum.GetNames(t).Contains(n)) { op = Enum.Parse(t, n); break; }
            con.Invoke(src, new[] { op });
        }

        static PlcBlock BuscarBloque(PlcBlockGroup g, string nombre)
        {
            var b = g.Blocks.Find(nombre);
            if (b != null) return b;
            foreach (PlcBlockUserGroup s in g.Groups)
            {
                b = BuscarBloque(s, nombre);
                if (b != null) return b;
            }
            return null;
        }

        /// DB_VisionIF = DB300 fijo (el puente Python/Snap7 lo lee por numero)
        public static void FijarNumeros(PlcSoftware plc)
        {
            var b = BuscarBloque(plc.BlockGroup, "DB_VisionIF");
            if (b == null) { Ui.Aviso("No encuentro DB_VisionIF para fijarlo a DB300"); return; }
            try
            {
                if (b.Number == 300 && !b.AutoNumber) return;
                b.AutoNumber = false;
                b.Number = 300;
                Console.WriteLine("  DB_VisionIF -> DB300");
            }
            catch (Exception ex) { Ui.Aviso("No puedo poner DB_VisionIF = DB300: " + Ui.Raiz(ex).Message); Ui.Pendiente("Pon DB_VisionIF como DB300 (sin numeracion automatica)."); }
        }

        public static bool ComprobarDbs(PlcSoftware plc)
        {
            var faltan = DbNecesarios.Where(n => BuscarBloque(plc.BlockGroup, n) == null).ToList();
            if (faltan.Count == 0) return true;
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine("Faltan en el PLC '" + plc.Name + "': " + string.Join(", ", faltan));
            Console.WriteLine("  Lanza sin --solo-hmi (importa las fuentes) o genera a mano las fuentes 01..07 y compila.");
            Console.WriteLine("  Si el proyecto tiene varios PLC, usa --plc <nombre> con el que tiene estos DB.");
            Console.ResetColor();
            return false;
        }

        public static bool Compilar(object objeto, string titulo)
        {
            var sp = objeto as IEngineeringServiceProvider;
            var comp = sp == null ? null : sp.GetService<ICompilable>();
            if (comp == null) { Ui.Aviso("No se puede compilar " + titulo + " por Openness"); return true; }
            Console.Write("Compilando " + titulo + "... ");
            var r = comp.Compile();
            Console.WriteLine(r.State + " (" + r.ErrorCount + " errores, " + r.WarningCount + " avisos)");
            if (r.ErrorCount > 0) Mensajes(r.Messages, 1);
            return r.ErrorCount == 0;
        }

        static void Mensajes(CompilerResultMessageComposition ms, int nivel)
        {
            foreach (CompilerResultMessage m in ms)
            {
                if (m.State == CompilerResultState.Error)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine(new string(' ', nivel * 2) + m.Path + ": " + m.Description);
                    Console.ResetColor();
                }
                Mensajes(m.Messages, nivel + 1);
            }
        }

        public static void Guardar(Project p)
        {
            try { p.Save(); Console.WriteLine("Proyecto guardado."); }
            catch (Exception ex)
            {
                Ui.Aviso("No se pudo guardar: " + Ui.Raiz(ex).Message);
                Ui.Pendiente("Guarda el proyecto a mano (si estas online: 'Deshacer conexion online' y guardar).");
            }
        }
    }
}
