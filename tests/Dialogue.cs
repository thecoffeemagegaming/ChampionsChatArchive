using System;
using System.Windows.Forms;
using System.Reflection;
using System.Linq;
class T28{
 static Library lib;
 static BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Instance;
 static T F<T>(string key){return (T)typeof(Library).GetField(key,flags).GetValue(lib);}
 static void Call(string key){typeof(Library).GetMethod(key,flags).Invoke(lib,null);}
 static void Load(string value){typeof(Library).GetField("rows",flags).SetValue(lib,Entry.Paste(value));Call("ResetFilters");}
 static string[] See(){return F<string[]>("shown");}
 static void Test(bool b,string name){if(!b)throw new Exception(name);Console.WriteLine(name);}
 [STAThread] static void Main(){
 lib=new Library();
 string a="[20:00] [Local] Blue Star@one: ",b="[20:01] [Local] Blue Star@one: ";
 Load(a+"Hello ((pause)) there.\r"+b+"How are you?\r"+b+"((brb))\r"+a+"Next.\r[20:03] [OOC] Blue@two: test\r[20:05] [Team] Other: OOC: busy");
 F<CheckBox>("ooc").Checked=true;
 Test(See().Length==3&&See()[0].EndsWith("Hello there."),"OOC, inline comments and channels");
 F<CheckBox>("chain").Checked=true;
 Test(See().Length==2&&See()[0]=="[20:00] [Local] Blue Star: Hello there. How are you?","First timestamp and filtered boundaries");
 var box=F<RichTextBox>("preview");box.Select(0,4);Call("Exclude");Test(See().Length==1,"Exclude full chain");
 typeof(Button).GetMethod("OnClick",flags).Invoke(F<Button>("restore"),new object[]{EventArgs.Empty});
 Test(See().Length==2,"Undo restores full chain");
 Call("ResetFilters");Test(See().Length==6&&See()[0].Contains("((pause))"),"Original restored");
 box.Select(0,See()[0].Length+6);Call("JoinSelection");Test(See().Length==5,"Selective joining");
 box.Select(0,0);Call("JoinSelection");Test(See().Length==6,"Clear joins");
 Load(a+"One\r[20:01] [Team] Blue Star@one: Two\r[20:02] [Team] Blue Star@two: Three\r[20:03] [Private] Blue@a → Red@b: a\r[20:04] [Private] Blue@a → Green@b: b");
 F<CheckBox>("chain").Checked=true;Test(See().Length==5,"Channel, handle and recipient boundaries");
 Load("[10:00] [Local] One: Yes\r[10:00] [Local] Two: No\r[10:01] [Local] One: Yes");
 F<CheckBox>("chain").Checked=true;F<TextBox>("search").Text="yes";Test(See().Length==2,"No joining across filtered speakers");
 lib.Dispose();UpdateTests.Run();DashboardTests.Run();StudioChecks.Run();
 }
}
