using System.Text.Json;
using System.Reflection;
using MyLibrary.App;
using MyLibrary.Data;

internal partial class Checks
{
    static void CheckSearchApi()
    {
        const string request = """{"Action":"Build","Text":"Natt","Rules":[],"Folder":"","Recursive":true,"Database":"","Library":""}""";
        string Build(string json)
        {
            using var input = new StringReader(json);
            using var output = new StringWriter();
            using var error = new StringWriter();
            Check(SearchApi.Run(input,output,error)==0 && error.ToString().Length==0,"Sök-API:t bygger frågan utan GUI");
            return output.ToString();
        }

        var plain = Build(request);
        using var query = JsonDocument.Parse(plain);
        Check(Build("\uFEFF"+request)==plain && query.RootElement.GetProperty("Parameters").GetProperty("$p0").GetString()=="natt",
            "Sök-API:t accepterar samma UTF-8-JSON med och utan BOM");
        Check(typeof(Library).Assembly.GetReferencedAssemblies().All(reference =>
            reference.Name is not ("System.Windows.Forms" or "PresentationFramework" or "PresentationCore" or "MyLibrary")),
            "Bibliotekskärnan kan användas utan ett UI-ramverk");
        Check(!typeof(Library).Assembly.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>()
            .Any(attribute=>attribute.AssemblyName=="MyLibrary"),"Appen når kärnan enbart genom dess publika kontrakt");
    }
}
