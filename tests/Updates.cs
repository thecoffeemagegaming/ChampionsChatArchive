using System;
class UpdateTests {
 public static void Run(){
  var r=Updates.Parse("{\"tag_name\":\"v2.10.0\"}");
  if(r.Number<=new Version("2.9.0"))throw new Exception("Version ordering");
  foreach(string tag in new[]{"v1.1.1-beta","../x","latest"}){
   try{Updates.Parse("{\"tag_name\":\""+tag+"\"}");throw new Exception("Invalid version");}
   catch(System.IO.InvalidDataException){}
  }
  var a=new Updates.Asset{size=3,digest="sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad"};
  if(!Updates.Verify(new byte[]{97,98,99},a)||Updates.Verify(new byte[]{97,98,98},a))throw new Exception("Digest validation");
  Console.WriteLine("Release version and integrity checks passed");
 }
}
