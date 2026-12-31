using System;using System.Linq;using Colossal.Mono.Cecil;
var resolver=new DefaultAssemblyResolver();resolver.AddSearchDirectory("refs");
var a=AssemblyDefinition.ReadAssembly("CityFlavours.dll",new ReaderParameters{AssemblyResolver=resolver});
foreach(var r in a.MainModule.AssemblyReferences)Console.WriteLine(r.Name+" "+r.Version);
if(!a.MainModule.Types.Single(t=>t.Name=="Mod").Interfaces.Any(i=>i.InterfaceType.FullName=="Game.Modding.IMod"))throw new Exception();
foreach(var r in a.MainModule.AssemblyReferences.Where(x=>x.Name!="netstandard")){
 var other=AssemblyDefinition.ReadAssembly("refs/"+r.Name+".dll");
 if(other.Name.Version!=r.Version)throw new Exception();
}
Console.WriteLine("IMod entry and referenced game library versions checked");
int members=0;
foreach(var m in a.MainModule.GetMemberReferences()){
 var name=m.DeclaringType.Scope?.Name;
 if(name==null||!(name=="Game"||name.StartsWith("Unity")||name.StartsWith("Colossal")))continue;
 if(m.Resolve()==null)throw new Exception(m.FullName);
 members++;
}
Console.WriteLine(members+" external game and engine member references resolved");
