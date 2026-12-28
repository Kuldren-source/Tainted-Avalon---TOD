using System; using System.IO; using System.Linq; using Mono.Cecil; using Mono.Cecil.Cil;
// Removes properties with neither getter nor setter before Cpp2IL copies them (same intent as upstream fix, issues #640/#641)
var src=args[0]; var dst=args[1];
var res=new DefaultAssemblyResolver(); res.AddSearchDirectory(Path.GetDirectoryName(src));
var asm=AssemblyDefinition.ReadAssembly(src,new ReaderParameters{AssemblyResolver=res,InMemory=true}); var mod=asm.MainModule;
var m=mod.GetTypes().First(t=>t.Name=="AsmResolverAssemblyPopulator").Methods.First(x=>x.Name=="CopyPropertiesInType");
var first=m.Body.Instructions[0]; if(first.OpCode!=OpCodes.Ldarg_0) throw new Exception("unexpected IL");
var fld=(FieldReference)first.Next.Operand; if(fld.Name!="Properties") throw new Exception("unexpected field "+fld);
var lt=fld.FieldType; var pt=mod.GetTypes().First(t=>t.Name=="PropertyAnalysisContext");
var g=pt.Methods.First(x=>x.Name=="get_Getter"); var s=pt.Methods.First(x=>x.Name=="get_Setter");
MethodReference L(string n){var d=lt.Resolve().Methods.First(x=>x.Name==n); var i=mod.ImportReference(d); var r=new MethodReference(n,i.ReturnType,lt){HasThis=true}; foreach(var p in i.Parameters) r.Parameters.Add(new ParameterDefinition(p.ParameterType)); return r;}
var il=m.Body.GetILProcessor(); var vi=new VariableDefinition(mod.TypeSystem.Int32); var vp=new VariableDefinition(pt); m.Body.Variables.Add(vi); m.Body.Variables.Add(vp); m.Body.InitLocals=true;
void E(Instruction i)=>il.InsertBefore(first,i);
var check=il.Create(OpCodes.Ldloc,vi); var dec=il.Create(OpCodes.Ldloc,vi); var top=il.Create(OpCodes.Ldarg_0);
E(il.Create(OpCodes.Ldarg_0));E(il.Create(OpCodes.Ldfld,fld));E(il.Create(OpCodes.Callvirt,L("get_Count")));E(il.Create(OpCodes.Ldc_I4_1));E(il.Create(OpCodes.Sub));E(il.Create(OpCodes.Stloc,vi));E(il.Create(OpCodes.Br,check));
E(top);E(il.Create(OpCodes.Ldfld,fld));E(il.Create(OpCodes.Ldloc,vi));E(il.Create(OpCodes.Callvirt,L("get_Item")));E(il.Create(OpCodes.Stloc,vp));
E(il.Create(OpCodes.Ldloc,vp));E(il.Create(OpCodes.Callvirt,g));E(il.Create(OpCodes.Brtrue,dec));
E(il.Create(OpCodes.Ldloc,vp));E(il.Create(OpCodes.Callvirt,s));E(il.Create(OpCodes.Brtrue,dec));
E(il.Create(OpCodes.Ldarg_0));E(il.Create(OpCodes.Ldfld,fld));E(il.Create(OpCodes.Ldloc,vi));E(il.Create(OpCodes.Callvirt,L("RemoveAt")));
E(dec);E(il.Create(OpCodes.Ldc_I4_1));E(il.Create(OpCodes.Sub));E(il.Create(OpCodes.Stloc,vi));
E(check);E(il.Create(OpCodes.Ldc_I4_0));E(il.Create(OpCodes.Bge,top));
asm.Write(dst); Console.WriteLine("patched");
