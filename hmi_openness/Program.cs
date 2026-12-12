using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Siemens.Engineering;

namespace EstuchadoraHmi
{
    internal static class Program
    {
        // Uso (con el proyecto abierto en TIA Portal V20):
        //   EstuchadoraHmi.exe [--plc PLC_1] [--hmi HMI_RT_1] [--conexion HMI_Connection_1] [--solo-hmi] [--sin-compilar]
        //   EstuchadoraHmi.exe --dump Est_Principal      (vuelca las propiedades de los elementos, sin tocar nada)
        [STAThread]
        static int Main(string[] args)
        {
            AppDomain.CurrentDomain.AssemblyResolve += ResolverTia;
            try { return Ejecutar(args); }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: " + Ui.Raiz(ex).Message);
                Console.ResetColor();
                return 1;
            }
        }

        static string Arg(string[] a, string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

        static int Ejecutar(string[] args)
        {
            string plcNombre = Arg(args, "--plc"), hmiNombre = Arg(args, "--hmi");
            string conexion = Arg(args, "--conexion") ?? "HMI_Connection_1";
            bool soloHmi = args.Contains("--solo-hmi"), sinCompilar = args.Contains("--sin-compilar");
            string dump = Arg(args, "--dump");

            using (var tia = Tia.Conectar())
            {
                var proyecto = tia.Projects.FirstOrDefault();
                if (proyecto == null) throw new InvalidOperationException("TIA Portal no tiene ningun proyecto abierto.");
                Console.WriteLine("Proyecto: " + proyecto.Name);
                var hmi = Tia.BuscarHmi(proyecto, hmiNombre);
                Console.WriteLine("HMI: " + Ui.Prop(hmi, "Name"));

                if (dump != null)
                {
                    var scr = Ui.Buscar(Ui.Prop(hmi, "Screens"), dump);
                    if (scr == null) throw new InvalidOperationException("No existe la pantalla " + dump);
                    int n = 0;
                    foreach (var it in (System.Collections.IEnumerable)Ui.Prop(scr, "ScreenItems"))
                        Ui.VolcarPropiedades(it, "dump_" + dump + "_" + (++n) + "_" + Ui.Prop(it, "Name") + ".txt");
                    return 0;
                }

                var plc = Tia.BuscarPlc(proyecto, plcNombre);
                Console.WriteLine("PLC: " + plc.Name);
                if (!soloHmi)
                {
                    var carpeta = BuscarCarpetaPlc();
                    Console.WriteLine("Importando fuentes de " + carpeta);
                    Tia.ImportarFuentes(plc, carpeta);
                    Tia.FijarNumeros(plc);
                    if (!sinCompilar && !Tia.Compilar(plc, "PLC"))
                        throw new InvalidOperationException("El PLC no compila: corrige los errores de arriba y relanza.");
                }
                if (!Tia.ComprobarDbs(plc)) return 2;

                var est = new Estuchadora(hmi, conexion);
                est.CrearTags();
                est.CrearPantallas();
                if (!sinCompilar) Tia.Compilar(hmi, "HMI");
                Tia.Guardar(proyecto);
            }

            Console.WriteLine();
            if (Ui.Pendientes.Count > 0)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.WriteLine("PASOS MANUALES PENDIENTES:");
                for (int i = 0; i < Ui.Pendientes.Count; i++) Console.WriteLine("  " + (i + 1) + ". " + Ui.Pendientes[i]);
                Console.ResetColor();
            }
            Console.ForegroundColor = Ui.Avisos > 0 ? ConsoleColor.Yellow : ConsoleColor.Green;
            Console.WriteLine("Terminado. Avisos: " + Ui.Avisos + ".");
            Console.ResetColor();
            return 0;
        }

        static string BuscarCarpetaPlc()
        {
            var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            while (d != null)
            {
                var c = Path.Combine(d.FullName, "PLC");
                if (File.Exists(Path.Combine(c, "01_Tipos.udt"))) return c;
                d = d.Parent;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "PLC");
        }

        /// Carga las DLL de Openness de la instalacion de TIA V20 (no se copian junto al exe)
        static Assembly ResolverTia(object s, ResolveEventArgs e)
        {
            var nombre = new AssemblyName(e.Name).Name;
            if (!nombre.StartsWith("Siemens.Engineering")) return null;
            var raiz = Environment.GetEnvironmentVariable("TIA_PUBLICAPI")
                       ?? @"C:\Program Files\Siemens\Automation\Portal V20\PublicAPI\V20";
            foreach (var dir in new[] { Path.Combine(raiz, "net48"), raiz })
            {
                var f = Path.Combine(dir, nombre + ".dll");
                if (File.Exists(f)) return Assembly.LoadFrom(f);
            }
            return null;
        }
    }
}
