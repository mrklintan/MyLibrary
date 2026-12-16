using System.Text.Json;
using System.Reflection;
using MyLibrary.App;
using MyLibrary.Data;
using MyLibrary.Search;

internal partial class Checks
{
    static void CheckFileRules(string temp)
    {
        var db=new Library(Path.Combine(temp,"file-rules.sqlite"));
        db.Init();
        var day=new DateTime(2026,3,29);
        const string path=@"C:\DJ\Å & X\Spår-1.mp3";
        using(var c=db.Open()){
            void Add(string name,long size,long duration,DateTime local,string bpm)=>Library.Exec(c,
                "INSERT INTO songs(path,name,size,duration,stamp,created,bpm,error) VALUES($p0,$p1,$p2,$p3,$p4,$p4,$p5,'')",
                name,Path.GetFileName(name),size,duration,local.ToUniversalTime().Ticks,bpm);
            Add(path,1572864,210,day,"99");
            Add(@"C:\DJ\Å X\Spår 1.mp3",1572865,3601,day.AddDays(1).AddTicks(-1),"120");
            Add(@"C:\DJ\2.mp3",1024,-1,day.AddDays(1),"");
            Add(@"C:\DJ\3.mp3",123,0,day.AddTicks(-1),"80");
        }
        int Count(string field,string mode,string value)=>db.Query("",true,[new(field,mode,value,"OCH")]).Rows.Count;
        Check(Count("Sökväg","Är exakt",path.ToUpperInvariant())==1 && Count("Sökväg","Innehåller",@"å & x\")==1 &&
            Count("Sökväg","Börjar med","c:/DJ/")==4,"Sökväg bevarar skiljetecken och hanterar svenska tecken");
        Check(Count("År","Är exakt","TOM")==4 && Count("År","Är exakt","2026")==0 &&
            Count("År","Innehåller inte","NULL")==0,"NULL i årtal kan sökas och uteslutas utan fel vid normalisering");
        var saved=db.SaveSearch(Library.BuildQuery("",true,[new("Storlek","Större än","1 MB","OCH")]));
        Check(db.Query(Library.BuildQuery("",true,[new("Sökväg","Är exakt",path,"OCH")],viewId:saved)).Rows.Count==1,
            "Sökväg inom sparad sökning har entydig SQL-kolumn");
        Check(Count("Storlek","Är exakt","1,5")==1 && Count("Storlek","Större än","1.5 MB")==1 &&
            Count("Storlek","Mindre än","1 kB")==1 && Count("Storlek","Är exakt","123 B")==1,
            "Storlek använder byte och strikta gränser med decimalpunkt eller komma");
        foreach(var field in new[]{"Skapad","Ändrad"})
            Check(Count(field,"Är exakt","2026-03-29")==2 && Count(field,"Nyare än","2026-03-29")==1 &&
                Count(field,"Äldre än","2026-03-29")==1,field+" jämför hela lokala dygn vid sommartidsbyte");
        Check(Count("Längd","Är exakt","3:30")==1 && Count("Längd","Större än","1:00:00")==1 &&
            Count("Längd","Mindre än","210")==1 && Count("BPM","Mindre än","100")==2,
            "Tid och BPM jämförs numeriskt och saknade värden räknas inte som noll");
        Check(!Engine.ValidValue("Längd","Är exakt","3:61") && !Engine.ValidValue("Storlek","Större än","-1") &&
            !Engine.ValidValue("Skapad","Är exakt","2026-02-29") && !Engine.ValidValue("Artist","Mindre än","1") &&
            !Library.Editable("Storlek") && !Library.Editable("Ändrad"),"Ogiltiga regler avvisas och sökfält blir inte taggar");
        Rule exclude=new("Sökväg","Är exakt",path,"INTE");
        Check(db.Query("",true,[exclude]).Rows.Count==3 && Engine.Preview([exclude]).StartsWith("INTE ("),
            "INTE gäller även första steget och syns i förhandsvisningen");
        Check(Count("Sökväg","Innehåller inte",@"Å & X")==3 &&
            Count("Filnamn","Innehåller inte","2 mp3")==3,"Innehåller inte negerar hela sökningen");
        Rule[] combined=[new("BPM","Är exakt","80","OCH"),new("BPM","Större än","90","ELLER"),exclude];
        Check(db.Query("",true,combined).Rows.Count==2 && Engine.Preview(combined).Contains(") OCH INTE ("),
            "INTE tar bort träffar från hela föregående OCH/ELLER-uttrycket");
        Check(db.Query("",true,[new("Storlek","Större än","1 MB","INTE")]).Rows.Count==2 &&
            db.Query("",true,[new("Sökväg","Innehåller inte",path,"INTE")]).Rows.Count==1,
            "INTE fungerar med filstorlek och dubbel negation");
        var both=db.Query("",true,[new("Storlek","Är exakt","1,5","OCH"),new("BPM","Större än","100","ELLER"),
            new("Längd","Mindre än","211","OCH")]);
        Check(both.Rows.Count==1 && (string)both.Rows[0]["Sökväg"]==path,"OCH efter ELLER gäller hela föregående uttrycket");
    }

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
