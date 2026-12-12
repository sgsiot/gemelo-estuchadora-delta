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

namespace EtiquetadoraHmi
{
    internal static class Tia
    {
        // Orden de importacion: tipos -> DBs globales -> funciones -> FBs -> DB instancia -> OB
        static readonly string[] Fuentes =
        {
            "01_Tipos.udt",
            "02_Datos.db",
            "03_Funciones.scl",
            "04_FB_SimEtiquetadora.scl",
            "05_FB_Etiquetadora.scl",
            "06_DB_Instancias.db",
            "07_Main.scl",
        };

        public static TiaPortal Conectar()
        {
            var proc = TiaPortal.GetProcesses().FirstOrDefault()
                       ?? throw new InvalidOperationException("Abre TIA Portal V20 con el proyecto antes de ejecutar");
            Console.WriteLine("Conectando a TIA Portal (acepta el dialogo de acceso Openness)...");
            return proc.Attach();
        }

        static IEnumerable<DeviceItem> Items(DeviceItemComposition items)
        {
            foreach (DeviceItem di in items)
            {
                yield return di;
                foreach (var sub in Items(di.DeviceItems)) yield return sub;
            }
        }

        static IEnumerable<Device> Dispositivos(Project p)
        {
            foreach (Device d in p.Devices) yield return d;
            foreach (var d in Grupos(p.DeviceGroups)) yield return d;
        }

        static IEnumerable<Device> Grupos(DeviceUserGroupComposition grupos)
        {
            foreach (DeviceUserGroup g in grupos)
            {
                foreach (Device d in g.Devices) yield return d;
                foreach (var d in Grupos(g.Groups)) yield return d;
            }
        }

        static IEnumerable<Software> Softwares(Project p)
        {
            foreach (var d in Dispositivos(p))
                foreach (var di in Items(d.DeviceItems))
                {
                    var sc = di.GetService<SoftwareContainer>();
                    if (sc?.Software != null) yield return sc.Software;
                }
        }

        public static PlcSoftware BuscarPlc(Project p) =>
            Softwares(p).OfType<PlcSoftware>().FirstOrDefault()
            ?? throw new InvalidOperationException("No se encuentra ningun PLC en el proyecto");

        public static Software BuscarHmiUnified(Project p) =>
            Softwares(p).FirstOrDefault(s => (s.GetType().FullName ?? "").Contains("HmiUnified"))
            ?? throw new InvalidOperationException("No se encuentra ningun HMI WinCC Unified en el proyecto");

        public static void ImportarFuentes(PlcSoftware plc, string carpeta)
        {
            Console.WriteLine("Importando fuentes desde " + carpeta);
            var fuentes = plc.ExternalSourceGroup.ExternalSources;
            foreach (var f in Fuentes)
            {
                var ruta = Path.Combine(carpeta, f);
                if (!File.Exists(ruta)) throw new FileNotFoundException("Falta la fuente", ruta);

                fuentes.Find(f)?.Delete();
                PlcExternalSource src = fuentes.CreateFromFile(f, ruta);
                Console.WriteLine("  generando bloques: " + f);
                try { src.GenerateBlocksFromSource(); }
                catch (Exception ex) when (f == "07_Main.scl")
                {
                    // Main ya existe y TIA no deja sustituirlo: basta con llamar a los DB a mano
                    Ui.Aviso("No se pudo generar Main (" + Ui.Raiz(ex).Message + "). Pon en tu Main: \"DB_SimEtiquetadora\"(); y \"DB_Etiquetadora\"();");
                }
            }
        }

        static readonly string[] DbsGemelo = { "DB_IO", "DB_Mando", "DB_Param", "DB_SimEtiquetadora", "DB_Etiquetadora" };

        static PlcBlock BuscarBloque(PlcBlockGroup g, string nombre)
        {
            var b = g.Blocks.Find(nombre);
            if (b != null) return b;
            foreach (PlcBlockUserGroup sub in g.Groups)
            {
                b = BuscarBloque(sub, nombre);
                if (b != null) return b;
            }
            return null;
        }

        /// Comprueba que los DB del gemelo existen en el PLC antes de crear los tags HMI.
        public static bool ComprobarDbs(PlcSoftware plc)
        {
            Console.WriteLine($"Comprobando los DB del gemelo en {plc.Name}...");
            var faltan = new List<string>();
            bool sinCompilar = false;
            foreach (var n in DbsGemelo)
            {
                var b = BuscarBloque(plc.BlockGroup, n);
                if (b == null) { faltan.Add(n); Console.WriteLine($"  {n,-16} NO EXISTE"); }
                else
                {
                    Console.WriteLine($"  {n,-16} ok{(b.IsConsistent ? "" : "  (sin compilar)")}");
                    sinCompilar |= !b.IsConsistent;
                }
            }
            if (faltan.Count == 0)
            {
                // sin compilar el HMI no "ve" las variables nuevas de los DB
                if (sinCompilar) Compilar(plc, "PLC");
                return true;
            }
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine();
            Console.WriteLine($"Faltan {faltan.Count} DB en el PLC '{plc.Name}': no se crean los tags HMI.");
            Console.WriteLine("  1) En TIA: 'Deshacer conexion online'.");
            Console.WriteLine("  2) Ejecuta EtiquetadoraHmi.exe sin --solo-hmi (importa las fuentes de la carpeta PLC y compila),");
            Console.WriteLine("     o genera a mano las fuentes 01..07 y compila el PLC.");
            Console.WriteLine("  3) Vuelve a lanzar EtiquetadoraHmi.exe --solo-hmi");
            Console.WriteLine("  Si el proyecto tiene varios PLC, la conexion HMI tiene que ir al que tiene estos DB.");
            Console.ResetColor();
            return false;
        }

        public static void Compilar(object objeto, string titulo)
        {
            ICompilable comp = null;
            if (objeto is IEngineeringServiceProvider sp)
                comp = sp.GetService<ICompilable>();
            else
            {
                // en V20 el Software HMI no expone la interfaz en compilacion: GetService<T> por reflexion
                var gs = objeto.GetType().GetMethods()
                    .FirstOrDefault(m => m.Name == "GetService" && m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
                try { comp = gs?.MakeGenericMethod(typeof(ICompilable)).Invoke(objeto, null) as ICompilable; }
                catch (Exception ex) { Ui.Aviso($"{titulo}: GetService fallo: {Ui.Raiz(ex).Message}"); }
            }
            if (comp == null)
            {
                Console.WriteLine($"  {titulo}: compilalo desde TIA (clic derecho > Compilar > Software (reconstruir todo))");
                return;
            }
            Console.WriteLine($"Compilando {titulo}...");
            var r = comp.Compile();
            Console.WriteLine($"  {titulo}: {r.State}  errores={r.ErrorCount}  avisos={r.WarningCount}");
            if (r.ErrorCount > 0) Mensajes(r.Messages, "    ");
        }

        static void Mensajes(CompilerResultMessageComposition msgs, string ind)
        {
            foreach (CompilerResultMessage m in msgs)
            {
                if (m.State == CompilerResultState.Error)
                    Console.WriteLine($"{ind}{m.Path}: {m.Description}");
                Mensajes(m.Messages, ind + "  ");
            }
        }
    }
}
