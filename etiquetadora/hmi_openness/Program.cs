// =====================================================================
//  EtiquetadoraHmi - TIA Portal V20 Openness
//  Gemelo digital de la etiquetadora a doble cara del video (garrafas de 5 L)
//  1) Importa las fuentes SCL de ..\PLC en el PLC y compila
//  2) Crea los tags HMI (tabla "Etiquetadora") y las pantallas Unified:
//       Etiquetadora (planta + alzado animados, cabezales, fallos) y Etq_Ajustes
//
//  Uso (con TIA Portal V20 abierto y el proyecto cargado):
//     EtiquetadoraHmi.exe                    -> PLC + HMI
//     EtiquetadoraHmi.exe --solo-plc
//     EtiquetadoraHmi.exe --solo-hmi
//     EtiquetadoraHmi.exe --plc "C:\ruta\PLC" --conexion "HMI_Connection_1"
// =====================================================================
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace EtiquetadoraHmi
{
    internal static class Program
    {
        const string PublicApiPorDefecto = @"C:\Program Files\Siemens\Automation\Portal V20\PublicAPI\V20\net48";

        [STAThread]
        static int Main(string[] args)
        {
            // los numeros que van dentro de los scripts JS tienen que salir con punto decimal
            // (con la cultura es-ES "2.7" saldria "2,7" y el script calcularia otra cosa)
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            // prioridad: variable de entorno > ruta usada al compilar > ruta por defecto
            var api = Environment.GetEnvironmentVariable("TIA_PUBLICAPI");
            if (string.IsNullOrEmpty(api))
                api = typeof(Program).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                          .FirstOrDefault(a => a.Key == "TiaPublicApi")?.Value;
            if (string.IsNullOrEmpty(api)) api = PublicApiPorDefecto;
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                var nombre = new AssemblyName(e.Name).Name + ".dll";
                var ruta = Path.Combine(api, nombre);
                return File.Exists(ruta) ? Assembly.LoadFrom(ruta) : null;
            };
            try { return Ejecutar(args); }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: " + Ui.Raiz(ex));
                Console.ResetColor();
                return 1;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static int Ejecutar(string[] args)
        {
            string Arg(string k, string def)
            {
                var i = Array.IndexOf(args, k);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : def;
            }
            bool soloPlc = args.Contains("--solo-plc");
            bool soloHmi = args.Contains("--solo-hmi");
            string conexion = Arg("--conexion", "HMI_Connection_1");
            string carpetaPlc = Arg("--plc", BuscarCarpetaPlc());

            var tia = Tia.Conectar();
            var proyecto = tia.Projects.FirstOrDefault()
                           ?? throw new InvalidOperationException("No hay ningun proyecto abierto en TIA Portal");
            Console.WriteLine("Proyecto: " + proyecto.Name);

            if (!soloHmi)
            {
                var plc = Tia.BuscarPlc(proyecto);
                Console.WriteLine("PLC: " + plc.Name);
                Tia.ImportarFuentes(plc, carpetaPlc);
                Tia.Compilar(plc, "PLC");
            }

            if (!soloPlc)
            {
                // los tags HMI solo se pueden enlazar si los DB del gemelo ya existen en el PLC
                if (!args.Contains("--forzar") && !Tia.ComprobarDbs(Tia.BuscarPlc(proyecto)))
                    return 2;

                var hmi = Tia.BuscarHmiUnified(proyecto);
                Console.WriteLine("HMI Unified: " + Ui.Prop(hmi, "Name"));
                var g = new Etiquetadora(hmi, conexion);
                g.CrearTags();
                g.CrearPantallas();
                Tia.Compilar(hmi, "HMI");
            }

            // Con un dispositivo online TIA no deja guardar desde Openness. Lo generado ya esta en el
            // proyecto abierto: basta con desconectar y guardar a mano.
            string guardado;
            try { proyecto.Save(); guardado = "Proyecto guardado."; }
            catch (Exception ex)
            {
                Ui.Aviso("No se pudo guardar: " + Ui.Raiz(ex).Message);
                guardado = "SIN GUARDAR: en TIA pulsa 'Deshacer conexion online' y guarda (Ctrl+S).";
            }
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"Terminado. Avisos: {Ui.Avisos}. {guardado}");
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
    }
}
