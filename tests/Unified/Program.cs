using MahjongCodex.App.Demo;
using MahjongCodex.App.Unified;
using MahjongCodex.Replay;

var library=(await DemoLibrary.LoadAsync(Path.Combine(args[0],"demo-v1"),default)).ToDictionary(m=>m.Id);
var home=Directory.CreateDirectory(Path.Combine("scratch","journal29-"+Guid.NewGuid().ToString("N"))).FullName;
var history=new JournalCommands(home,library);
foreach(var format in new[]{"east_only","hanchan"})
{
    var m=library.Values.First(x=>x.Format==format);
    MatchJournal.Save(home,m.Id,m.Format,m.EventCount,m.Hands.SelectMany(h=>h.Turns).Select(t=>t.Seq).ToArray(),m.FinalScores);
}
string Run(params string[] args)
{
    using var output=new StringWriter();
    history.Execute(output,args);
    return output.ToString();
}
void Check(bool ok) { if(!ok) throw new InvalidDataException("unexpected journal output"); }
Check(Run("list","east").Contains("#1") && !Run("list","east").Contains("#2"));
Check(Run("list","south").Contains("#2") && !Run("list","south").Contains("#1"));
Check(Run("show","1","1","1").Contains("所选范围共 1 巡"));
Check(Run("diff","2").Contains("动作不同"));
Run("export","1");
try { Run("export","1"); throw new Exception("overwritten"); } catch(IOException) {}
Run("import","1");
Check(Run("list").Contains("#3"));
File.WriteAllText(Path.Combine(home,"match-1.mcj"),"{}");
try { Run("import","1"); throw new Exception("invalid import"); } catch(InvalidDataException) {}
Check(!Run("list").Contains("#4"));
Console.WriteLine("PASS journal filters, turn, differences, export, no overwrite, import, corrupt input");
