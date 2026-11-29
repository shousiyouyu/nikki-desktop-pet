using System;
using System.IO;
using System.Reflection;
using System.Windows.Media;
internal static class AppFonts {
 private static FontFamily Load(string name) { string folder=Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location),"Fonts");return new FontFamily(new Uri(folder+Path.DirectorySeparatorChar),"./#"+name); }
 public static FontFamily Logo { get {return Load("龚帆乐淘体");} }
 public static FontFamily Body { get {return Load("思源黑体 CN Medium");} }
 public static FontFamily Key { get {return Load("CUTE PANDAPAN");} }
}
