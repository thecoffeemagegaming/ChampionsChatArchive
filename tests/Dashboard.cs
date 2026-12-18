using System;
using System.IO;
using System.Linq;
class DashboardTests{
 static void Reject(Action action){try{action();}catch(IOException){return;}throw new Exception("Expected rejection");}
 public static void Run(){
  string sandbox=Path.GetFullPath(Path.Combine("work",Guid.NewGuid().ToString("N")));
  var store=new LogStore(sandbox);
  string[] lines={"[12:00] [Local] One: Good morning.","[12:01] [Local] Two: Hello."};
  if(store.List().Length!=0)throw new Exception("Expected empty library");
  var first=store.Save("Blue Star","Morning",lines);
  var second=store.Save("Other","Morning",lines);
  if(store.Characters().Length!=2 || store.List().Length!=2)throw new Exception("Character grouping");
  Reject(()=>store.Save("Blue Star","Morning",new[]{"overwrite"}));
  Reject(()=>store.Save("..","Escape",lines));
  Reject(()=>store.Save("Hero","../file",lines));
  Reject(()=>store.Save("NUL","foo",lines));
  var dest=store.Rename(new FileInfo(first),"Morning patrol");
  if(!File.ReadAllLines(dest).SequenceEqual(lines)||File.Exists(first)||!File.Exists(second))throw new Exception("Rename failed");
  store.Save("Blue Star","Next",lines);
  Reject(()=>store.Rename(new FileInfo(dest),"Next"));
  if(new LogStore(sandbox).List().Length!=3)throw new Exception("Reopen failed");
  Console.WriteLine("Dashboard grouping, separate titles, no overwrite, rename and reopening passed");
 }
}
