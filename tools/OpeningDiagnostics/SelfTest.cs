using System.Text;
using System.Text.Json;
using helengine.demake.unreal3;

internal static class SelfTest {
    public static int Integration(string root){
        Run();if(Directory.Exists(root)||File.Exists(root))throw new IOException("Choose a new synthetic test directory.");Directory.CreateDirectory(root);
        var raw=Fixture();Directory.CreateDirectory(Path.Combine(root,"base"));Directory.CreateDirectory(Path.Combine(root,"DLC"));
        File.WriteAllBytes(Path.Combine(root,"base","one.xxx"),raw);File.WriteAllBytes(Path.Combine(root,"DLC","one.xxx"),raw);
        string inventory=Path.Combine(root,"inventory.jsonl"),selection=Path.Combine(root,"selection.json");
        // Write compact JSONL explicitly; report JSON remains indented.
        File.WriteAllLines(inventory,new[]{"base/one.xxx","DLC/one.xxx"}.Select(file=>JsonSerializer.Serialize(new Program.Inventory(file,raw.Length,8,PackageTable.Hash(raw.AsSpan(0,8))))));
        void Selection(string pattern)=>File.WriteAllText(selection,JsonSerializer.Serialize(new Program.Selection(727,75,[pattern],["Surface"],null,null,null),Program.Json));
        int Check(string name,int expected){string output=Path.Combine(root,name+".json");int result=Program.Main([root,inventory,selection,output]);if(result!=expected)throw new InvalidDataException($"{name}: expected {expected}, got {result}");return result;}
        Selection("*.xxx");Check("both-scopes",2);
        using(var report=JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"both-scopes.json"))))if(report.RootElement.GetProperty("excludedDlc").GetArrayLength()!=1||report.RootElement.GetProperty("success").GetInt32()!=1)throw new InvalidDataException("DLC must be excluded from base tables.");
        Selection("base/*");Check("base-only",2);Selection("missing/*");Check("absence",3);
        Selection("base/*");var changed=raw.ToArray();changed[4]^=1;File.WriteAllBytes(Path.Combine(root,"base","one.xxx"),changed);Check("changed-data",1);
        Console.WriteLine("PASS 5 integration checks: scopes, two criteria, absence, changed data. Reports are synthetic.");return 0;
    }
    public static int Run(){int checks=0;
        void Check(bool result,string name){if(!result)throw new InvalidDataException("Failed: "+name);checks++;}
        void Reject(Action action,string name){try{action();}catch(InvalidDataException){checks++;return;}throw new InvalidDataException("Accepted: "+name);}
        Check(Program.IsDlc("DLC/DLCB/Cooked/a.xxx"),"DLC scope");Check(!Program.IsDlc("XGame/Cooked/a.xxx"),"base scope");
        Check(Program.Match("*/S_Light*.xxx","XGame/Cooked/S_Light_P.xxx"),"map selection");Check(!Program.Match("*/S_Light*.xxx","XGame/Cooked/S_TWN_P.xxx"),"alternate selection");
        byte[] raw=Fixture();var table=PackageTable.Open("synthetic.xxx",raw);Check(table.Exports is [{Kind:"Surface",Name:"Panel_1"}],"shared 727 tables");Check(table.ObjectPath(1)=="synthetic.Panel_1","object provenance");
        var wrapped=Outer(raw);Check(PackageChunks.HasBlockPrefix(wrapped),"outer LZO signature");Check(PackageChunks.UnwrapLzo(wrapped).SequenceEqual(raw),"lossless shared outer LZO");Reject(()=>PackageChunks.UnwrapLzo(wrapped[..^1]),"truncated outer LZO");
        var row=new Program.Inventory("synthetic.xxx",raw.Length,8,PackageTable.Hash(raw.AsSpan(0,8)));Program.ValidateInventory(row,raw);checks++;
        var changed=raw.ToArray();changed[4]^=1;Reject(()=>Program.ValidateInventory(row,changed),"changed prefix");Reject(()=>Program.ValidateInventory(row,raw[..^1]),"changed length");
        changed=raw.ToArray();changed[6]^=1;Reject(()=>PackageTable.Open("other",changed),"unsupported licensee");Reject(()=>PackageTable.Open("short",raw[..10]),"truncated package");
        var bad=new PackageTable("bad","",0,"",[],[new(1,"Class","Loop",1,0,0,0,0,0,0,"")]);Reject(()=>bad.ObjectPath(1),"ancestry cycle");
        Console.WriteLine($"PASS {checks} synthetic checks; no private data, Python or external codec.");return 0;
    }
    // Independent synthetic table fixture; no game data.
    static byte[] Outer(byte[] raw){using var s=new MemoryStream();using var w=new BinaryWriter(s);int run=raw.Length-18,size=raw.Length+5+(run-1)/255;w.Write(PackageVersion.Tag);foreach(int n in new[]{131072,size,raw.Length,size,raw.Length})w.Write(n);w.Write((byte)0);while(run>255){w.Write((byte)0);run-=255;}w.Write((byte)run);w.Write(raw);w.Write(new byte[]{17,0,0});return s.ToArray();}
    static byte[] Fixture(){using var s=new MemoryStream();using var w=new BinaryWriter(s,Encoding.UTF8,true);byte[] folder=Encoding.Latin1.GetBytes("Sample\0");int summary=24+folder.Length,start=summary+96;w.Write(new byte[start]);
        foreach(string name in new[]{"Core","Class","Surface","Panel"}){var b=Encoding.Latin1.GetBytes(name+"\0");w.Write(b.Length);w.Write(b);w.Write(0L);}int imports=(int)s.Position;
        foreach(int n in new[]{0,0,1,0,0,2,0})w.Write(n);int exports=(int)s.Position,end=exports+48;foreach(int n in new[]{-1,0,0,3,2,0,0,0,4,end,1,0})w.Write(n);w.Write(1357);
        s.Position=0;w.Write(PackageVersion.Tag);w.Write(75<<16|727);w.Write(start);w.Write(end);w.Write(folder.Length);w.Write(folder);w.Write(0);foreach(int n in new[]{4,start,1,exports,1,imports,end})w.Write(n);
        s.Position=summary+48;foreach(int n in new[]{1,1,4,0,0,0})w.Write(n);return s.ToArray();}
}
