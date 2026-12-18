using System.IO.Enumeration;
using System.Text.Json;
using helengine.demake.unreal3;

internal static class Program {
    internal static readonly JsonSerializerOptions Json = new(){PropertyNamingPolicy=JsonNamingPolicy.CamelCase,WriteIndented=true,PropertyNameCaseInsensitive=true};
    public static int Main(string[] args) {
        try {
            if(args is ["--self-test"]) return SelfTest.Run();
            if(args is ["--self-test",var testRoot]) return SelfTest.Integration(testRoot);
            if(args is ["--summary",var input]) return Summary(input);
            if(args.Length!=4) throw new ArgumentException("Usage: OpeningDiagnostics <installation-root> <inventory.jsonl> <selection.json> <new-report.json> | --self-test");
            var cfg=JsonSerializer.Deserialize<Selection>(File.ReadAllText(args[2]),Json)??throw new InvalidDataException("Empty selection.");
            if(cfg.Patterns.Length==0 || cfg.Version!=727 || cfg.Licensee!=75) throw new InvalidDataException("This consumer requires explicit patterns and the verified PC 727/75 variant.");
            string root=Path.GetFullPath(args[0]);
            var inventory=File.ReadLines(args[1]).Select(s=>JsonSerializer.Deserialize<Inventory>(s,Json)??throw new InvalidDataException("Invalid inventory row.")).ToArray();
            if(inventory.Any(x=>!PackageFiles.IsRelative(x.File)) || inventory.Select(x=>x.File).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=inventory.Length)throw new InvalidDataException("Unsafe or duplicated inventory path.");
            var selected=inventory.Where(x=>cfg.Patterns.Any(p=>Match(p,x.File))).ToArray();
            var excluded=selected.Where(x=>IsDlc(x.File)).Select(x=>x.File).ToArray();
            var results=new List<object>(); int errors=0,success=0;
            var configuration=new List<object>();
            foreach(var file in cfg.ConfigFiles??[]){
                try{
                    if(!PackageFiles.IsRelative(file))throw new InvalidDataException("Unsafe configuration path.");
                    string path=Path.Combine(root,file),hash=PackageFiles.Digest(path);var lines=File.ReadAllLines(path);
                    if(hash!=PackageFiles.Digest(path))throw new InvalidDataException("Configuration changed during read.");
                    configuration.Add(new{file,sha256=hash,matches=lines.Select((text,index)=>new{line=index+1,text}).Where(x=>(cfg.ConfigTerms??[]).Any(t=>x.text.Contains(t,StringComparison.OrdinalIgnoreCase))).ToArray()});
                }catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException){configuration.Add(new{file,failure=e.Message});errors++;}
            }
            foreach(var row in selected.Where(x=>!IsDlc(x.File))) {
                try {
                    var bytes=PackageFiles.Read(Path.Combine(root,row.File));
                    ValidateInventory(row,bytes);
                    bool outer=PackageChunks.HasBlockPrefix(bytes);
                    var unwrapped=outer?PackageChunks.UnwrapLzo(bytes):bytes;
                    var v=PackageVersion.Read(unwrapped);
                    if(v!=new PackageVersion(cfg.Version,cfg.Licensee,false))throw new InvalidDataException("Unexpected variant: "+v);
                    var package=new PropertyPackage(row.File,unwrapped);var table=package.Table;
                    var dependencies=table.Imports.Where(i=>i.Parent==0).Select(i=>new {i.Id,i.Kind,i.Name,candidates=inventory.Where(r=>Path.GetFileNameWithoutExtension(r.File).Equals(i.Name,StringComparison.OrdinalIgnoreCase)&&r.File.EndsWith(".xxx",StringComparison.OrdinalIgnoreCase)).Select(r=>new {r.File,dlc=IsDlc(r.File)}).ToArray()}).ToArray();
                    var objects=table.Exports.Where(e=>cfg.ClassPatterns.Any(p=>Match(p,e.Kind))).Select(e=>new {e.Id,e.Kind,e.Name,path=table.ObjectPath(e.Id),e.Parent,e.Class,e.Super,e.Archetype,e.Offset,e.Bytes,e.Sha256,properties=Probe(package,e.Id,cfg.PropertyStart)}).ToArray();
                    results.Add(new{row.File,status="tables-read",sourceSha256=PackageTable.Hash(bytes),unwrappedSha256=PackageTable.Hash(unwrapped),outerLzo=outer,variant=v.ToString(),table.ExpandedSha256,table.ExpandedBytes,imports=table.Imports.Length,exports=table.Exports.Length,classes=table.Exports.GroupBy(e=>e.Kind).ToDictionary(g=>g.Key,g=>g.Count()),dependencies,objects});success++;
                }catch(Exception e)when(e is IOException or InvalidDataException or ArgumentException or OverflowException){results.Add(new{row.File,status="error",failure=e.Message});errors++;}
            }
            var report=new{schemaVersion=1,installationRoot=root,inventorySha256=PackageFiles.Digest(args[1]),selectionSha256=PackageFiles.Digest(args[2]),harnessAssemblySha256=PackageFiles.Digest(typeof(PackageTable).Assembly.Location),candidateInterpretation="Package-name selection is a hypothesis; no ten-minute coverage or gameplay ordering is asserted.",eventOrdering="UNRESOLVED: table order, IDs, parent relations and scalar property references do not establish runtime order. Kismet arrays/native execution require verified shared harness support.",externalContent="Outer .xxx LZO is decoded in memory by UE3 Harness. External bulk/audio data is neither decoded nor copied.",selected=selected.Length,success,errors,excludedDlc=excluded,configuration,results};
            using var output=new FileStream(args[3],FileMode.CreateNew);JsonSerializer.Serialize(output,report,Json);
            Console.WriteLine($"OpeningDiagnostics selected={selected.Length} tables={success} errors={errors} excludedDlc={excluded.Length} eventOrder=unresolved report={Path.GetFullPath(args[3])}");
            return errors>0?1:success==0?3:2;
        } catch(Exception e){Console.Error.WriteLine(e.Message);return 1;}
    }
    internal static bool Match(string pattern,string value)=>FileSystemName.MatchesSimpleExpression(pattern,value,true);
    static int Summary(string input){
        using var document=JsonDocument.Parse(File.ReadAllText(input));var root=document.RootElement;
        int errors=root.GetProperty("errors").GetInt32(),success=root.GetProperty("success").GetInt32();
        foreach(var r in root.GetProperty("results").EnumerateArray()){
            if(r.GetProperty("status").GetString()!="tables-read"){Console.WriteLine($"ERROR {r.GetProperty("file")} {r.GetProperty("failure")}");continue;}
            var objects=r.GetProperty("objects").EnumerateArray().ToArray();
            int loaded=objects.Count(x=>x.GetProperty("kind").GetString()!.Contains("LevelLoaded",StringComparison.OrdinalIgnoreCase));
            Console.WriteLine($"{r.GetProperty("file")} exports={r.GetProperty("exports")} imports={r.GetProperty("imports")} selectedObjects={objects.Length} levelLoadedCandidates={loaded} dependencies={r.GetProperty("dependencies").GetArrayLength()}");
        }
        Console.WriteLine($"tables={success} errors={errors} eventOrder=unresolved");return errors>0?1:success==0?3:2;
    }
    internal static bool IsDlc(string file)=>file.Split('/').Any(p=>p.Equals("DLC",StringComparison.OrdinalIgnoreCase));
    internal static void ValidateInventory(Inventory row,byte[] bytes){
        if(bytes.LongLength!=row.Bytes || row.PrefixBytes<0||row.PrefixBytes>bytes.Length || PackageTable.Hash(bytes.AsSpan(0,row.PrefixBytes))!=row.PrefixSha256)throw new InvalidDataException("Inventory length/prefix hash changed; refresh inventory. Full package SHA-256 is recorded independently.");
    }
    static object Probe(PropertyPackage package,int id,int? start){
        if(start==null)return new{status="not-requested",reason="Class-specific property prefix is not asserted."};
        try {var p=package.ReadTagged(id,start.Value);return new{status="candidate-only",start,items=p.Items.Select(t=>new{name=t.Name.Text,type=t.Type.Text,t.ArrayIndex,t.Offset,t.DeclaredSize,value=t.Value,rawValueSha256=PackageTable.Hash(t.RawValue.Span)}).ToArray(),opaqueTailBytes=p.NativeTail.Length};}
        catch(Exception e)when(e is InvalidDataException or OverflowException or ArgumentException){return new{status="unread",start,failure=e.Message};}
    }
    internal sealed record Inventory(string File,long Bytes,int PrefixBytes,string PrefixSha256);
    internal sealed record Selection(ushort Version,ushort Licensee,string[] Patterns,string[] ClassPatterns,int? PropertyStart,string[]? ConfigFiles,string[]? ConfigTerms);
}
