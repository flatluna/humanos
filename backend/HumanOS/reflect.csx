using System;
using System.Reflection;
using System.Linq;
var asm = Assembly.LoadFrom(@"C:\Users\JorgePerezLuna\.nuget\packages\pdfpig\0.1.9\lib\netstandard2.0\PdfPig.dll");
var types = asm.GetTypes().Where(t => t.Name.Contains("Subpath") || t.Name.Contains("PdfPath") || t.Name=="Line" || t.Name=="BezierCurve" || t.Name=="Move" || t.Name=="Close");
foreach (var t in types) {
    Console.WriteLine("== " + t.FullName);
    foreach (var m in t.GetMembers(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly)) Console.WriteLine("   " + m);
}
