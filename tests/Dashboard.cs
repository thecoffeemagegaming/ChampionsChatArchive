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
  string custom=LogStore.NewFolder(sandbox,"Roleplay");
  Reject(()=>LogStore.At(custom,false));
  if(Directory.Exists(custom))throw new Exception("Missing folders must not be recreated automatically");
  var picked=LogStore.At(custom,true);picked.Probe();
  if(Directory.GetFiles(custom).Length!=0)throw new Exception("Folder probe left a file");
  string path=picked.Save("Blue Star","Patrol",lines);
  if(path!=Path.Combine(custom,"Blue Star","Patrol.txt"))throw new Exception("Unexpected extra Logs subfolder");
  var reopened=LogStore.At(custom,false);
  if(reopened.List().Length!=1 || store.List().Length!=3)throw new Exception("Folder selection changed previous logs");
  Reject(()=>LogStore.NewFolder(sandbox,"Roleplay"));
  Reject(()=>LogStore.NewFolder(sandbox,".."));
  Reject(()=>LogStore.At(Path.Combine(sandbox,"Champions Online","Saved"),true));
  if(Directory.Exists(Path.Combine(sandbox,"Champions Online")))throw new Exception("Unsafe directory created");
  Console.WriteLine("Folder selection, creation, switching, probe cleanup and game protection passed");
  Console.WriteLine("Dashboard grouping, separate titles, no overwrite, rename and reopening passed");
 }
}
