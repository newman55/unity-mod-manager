using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using dnlib.DotNet;

namespace UnityModManagerNet.ConsoleInstaller
{
    public class Utils
    {
        static Utils()
        {

        }

        public static Version ParseVersion(string str)
        {
            var array = str.Split('.');
            if (array.Length >= 4)
            {
                var regex = new Regex(@"\D");
                return new Version(int.Parse(regex.Replace(array[0], "")), int.Parse(regex.Replace(array[1], "")), int.Parse(regex.Replace(array[2], "")), int.Parse(regex.Replace(array[3], "")));
            }
            else if (array.Length >= 3)
            {
                var regex = new Regex(@"\D");
                return new Version(int.Parse(regex.Replace(array[0], "")), int.Parse(regex.Replace(array[1], "")), int.Parse(regex.Replace(array[2], "")));
            }
            else if (array.Length >= 2)
            {
                var regex = new Regex(@"\D");
                return new Version(int.Parse(regex.Replace(array[0], "")), int.Parse(regex.Replace(array[1], "")));
            }
            else if (array.Length >= 1)
            {
                var regex = new Regex(@"\D");
                return new Version(int.Parse(regex.Replace(array[0], "")), 0);
            }

            Log.Print($"Error parsing version '{str}'.");
            return new Version();
        }

        public static bool IsDirectoryWritable(string dirpath)
        {
            try
            {
                if (Directory.Exists(dirpath))
                    using (FileStream fs = File.Create(Path.Combine(dirpath, Path.GetRandomFileName()), 1, FileOptions.DeleteOnClose))
                    {; }
                return true;
            }
            catch
            {
                Log.Print($"Directory '{dirpath}' does not have write permission.");
                return false;
            }
        }

        public static bool IsFileWritable(string filepath)
        {
            try
            {
                if (File.Exists(filepath))
                    using (FileStream fs = File.OpenWrite(filepath))
                    {; }
                return true;
            }
            catch
            {
                Log.Print($"File '{filepath}' does not have write permission.");
                return false;
            }
        }

        public static bool RemoveReadOnly(string filepath)
        {
            try
            {
                if (File.Exists(filepath))
                {
                    var fi = new FileInfo(filepath);
                    fi.Attributes &= ~System.IO.FileAttributes.ReadOnly;
                }
                return true;
            }
            catch (Exception e)
            {
                Log.Print(e.ToString());
            }
            return false;
        }

        public static bool TryParseEntryPoint(string str, out string assembly)
        {
            assembly = string.Empty;
            return TryParseEntryPoint(str, out assembly, out _, out _, out _);
        }

        public static bool TryParseEntryPoint(string str, out string assembly, out string @class, out string method, out string insertionPlace)
        {
            assembly = string.Empty;
            @class = string.Empty;
            method = string.Empty;
            insertionPlace = string.Empty;

            var regex = new Regex(@"(?:(?<=\[)(?'assembly'.+(?>\.dll))(?=\]))|(?:(?'class'[\w|\.]+)(?=\.))|(?:(?<=\.)(?'func'\w+))|(?:(?<=\:)(?'mod'\w+))", RegexOptions.IgnoreCase);
            var matches = regex.Matches(str);
            var groupNames = regex.GetGroupNames();

            if (matches.Count > 0)
            {
                foreach (Match match in matches)
                {
                    foreach (var group in groupNames)
                    {
                        if (match.Groups[group].Success)
                        {
                            switch (group)
                            {
                                case "assembly":
                                    assembly = match.Groups[group].Value;
                                    break;
                                case "class":
                                    @class = match.Groups[group].Value;
                                    break;
                                case "func":
                                    method = match.Groups[group].Value;
                                    if (method == "ctor")
                                        method = ".ctor";
                                    else if (method == "cctor")
                                        method = ".cctor";
                                    break;
                                case "mod":
                                    insertionPlace = match.Groups[group].Value.ToLower();
                                    break;
                            }
                        }
                    }
                }
                //Log.Print(assembly);
                //Log.Print(@class);
                //Log.Print(method);
                //Log.Print(insertionPlace);
            }

            var hasError = false;

            if (string.IsNullOrEmpty(assembly))
            {
                hasError = true;
                Log.Print("Assembly name not found.");
            }

            if (string.IsNullOrEmpty(@class))
            {
                hasError = true;
                Log.Print("Class name not found.");
            }

            if (string.IsNullOrEmpty(method))
            {
                hasError = true;
                Log.Print("Method name not found.");
            }

            if (hasError)
            {
                Log.Print($"Error parsing EntryPoint '{str}'.");
                return false;
            }

            return true;
        }

        public static bool TryGetEntryPoint(ModuleDefMD assemblyDef, string str, out MethodDef foundMethod, out string insertionPlace, bool createConstructor = false)
        {
            foundMethod = null;

            if (!TryParseEntryPoint(str, out var assembly, out var className, out var methodName, out insertionPlace))
            {
                return false;
            }

            var targetClass = assemblyDef.Types.FirstOrDefault(x => x.FullName == className);
            if (targetClass == null)
            {
                Log.Print($"Class '{className}' not found.");
                return false;
            }

            foundMethod = targetClass.Methods.FirstOrDefault(x => x.Name == methodName);
            if (foundMethod == null)
            {
                if (createConstructor && methodName == ".cctor")
                {
                    //var m = new MethodDefUser(".cctor", assemblyDef.CorLibTypes.Void, MethodAttributes.Private | MethodAttributes.RTSpecialName | MethodAttributes.SpecialName | MethodAttributes.Static);
                    var typeDef = ModuleDefMD.Load(typeof(Utils).Module).Types.FirstOrDefault(x => x.FullName == typeof(Utils).FullName);
                    var method = typeDef.Methods.FirstOrDefault(x => x.Name == ".cctor");
                    if (method != null)
                    {
                        typeDef.Methods.Remove(method);
                        targetClass.Methods.Add(method);
                        foundMethod = method;
                        
                        return true;
                    }
                }
                Log.Print($"Method '{methodName}' not found.");
                return false;
            }

            return true;
        }

        public static string ResolveOSXFileUrl(string url)
        {
            Process p = new Process();
            p.StartInfo.UseShellExecute = false;
            p.StartInfo.RedirectStandardOutput = true;
            p.StartInfo.FileName = "osascript";
            p.StartInfo.Arguments = $"-e \"get posix path of posix file \\\"{url}\\\"\"";
            p.Start();
            string output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return output.TrimEnd();
        }

        public static bool IsPlatform(OSPlatform platform)
        {
            return RuntimeInformation.IsOSPlatform(platform);
        }

        public static bool IsWindowsPlatform()
        {
            return IsPlatform(OSPlatform.Windows);
        }

        public static bool IsUnixPlatform()
        {
            int p = (int)Environment.OSVersion.Platform;
            return (p == 4) || (p == 6) || (p == 128);
        }

        public static bool IsMacPlatform()
        {
            // Mono reports macOS as PlatformID.Unix, so Environment.OSVersion can not tell it from Linux.
            return IsPlatform(OSPlatform.OSX);
        }

        public static bool IsLinuxPlatform()
        {
            return IsPlatform(OSPlatform.Linux);
        }

        public static bool MakeBackup(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Copy(path, $"{path}.backup_", true);
                }
            }
            catch (Exception e)
            {
                Log.Print(e.Message);
                return false;
            }

            return true;
        }

        public static bool MakeBackup(List<string> arr)
        {
            try
            {
                foreach (var path in arr)
                {
                    if (File.Exists(path))
                    {
                        File.Copy(path, $"{path}.backup_", true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Print(e.Message);
                return false;
            }

            return true;
        }

        public static bool RestoreBackup(string path)
        {
            try
            {
                var backup = $"{path}.backup_";
                if (File.Exists(backup))
                {
                    File.Copy(backup, path, true);
                }
            }
            catch (Exception e)
            {
                Log.Print(e.Message);
                return false;
            }

            return true;
        }

        public static bool RestoreBackup(List<string> arr)
        {
            try
            {
                foreach (var path in arr)
                {
                    var backup = $"{path}.backup_";
                    if (File.Exists(backup))
                    {
                        File.Copy(backup, path, true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Print(e.Message);
                return false;
            }

            return true;
        }

        public static bool DeleteBackup(string path)
        {
            try
            {
                var backup = $"{path}.backup_";
                if (File.Exists(backup))
                {
                    File.Delete(backup);
                }
            }
            catch (Exception e)
            {
                Log.Print(e.Message);
                return false;
            }

            return true;
        }

        public static bool DeleteBackup(List<string> arr)
        {
            try
            {
                foreach (var path in arr)
                {
                    var backup = $"{path}.backup_";
                    if (File.Exists(backup))
                    {
                        File.Delete(backup);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Print(e.Message);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Names to look for the game under. On macOS the folder and the app are often named after the game or its executable.
        /// </summary>
        private static string[] GetFolderNames(GameInfo game)
        {
            if (!IsMacPlatform())
                return new[] { game.Folder };

            return new[] { game.Folder, game.Name, Path.GetFileNameWithoutExtension(game.GameExe) }
                .Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>
        /// On macOS the game is an app bundle. For a folder that holds the bundle this returns the bundle, otherwise the path itself.
        /// </summary>
        public static string ResolveMacGamePath(string path, GameInfo game)
        {
            if (!IsMacPlatform() || string.IsNullOrEmpty(path) || !Directory.Exists(path))
                return path;

            if (path.Length > 1)
                path = path.TrimEnd(Path.DirectorySeparatorChar);

            if (path.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                return path;

            var apps = Directory.GetDirectories(path, "*.app");
            var names = GetFolderNames(game);
            return apps.FirstOrDefault(x => names.Contains(Path.GetFileNameWithoutExtension(x), StringComparer.OrdinalIgnoreCase))
                ?? (apps.Length == 1 ? apps[0] : path);
        }

        public static string FindGameFolder(GameInfo game)
        {
            return GetFolderNames(game).Select(FindGameFolder).Where(x => x != null).Select(x => ResolveMacGamePath(x, game)).FirstOrDefault();
        }

        private static string FindGameFolder(string str)
        {
            string[] disks = new string[] { @"C:\", @"D:\", @"E:\", @"F:\" };
            string[] roots = new string[] { "Games", "Program files", "Program files (x86)", "" };
            string[] folders = new string[] { @"Steam\SteamApps\common", @"GoG Galaxy\Games", "" };
            if (Utils.IsUnixPlatform())
            {
                disks = new string[] { Environment.GetEnvironmentVariable("HOME") };
                roots = new string[] { "Library/Application Support", ".steam" };
                folders = new string[] { "Steam/SteamApps/common", "steam/steamapps/common", "Steam/steamapps/common" };
            }
            foreach (var disk in disks)
            {
                foreach (var root in roots)
                {
                    foreach (var folder in folders)
                    {
                        var path = Path.Combine(disk, root, folder, str);
                        if (Directory.Exists(path))
                        {
                            return path;
                        }
                    }
                }
            }
            return null;
        }

        public static string FindManagedFolder(string path)
        {
            if (path.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                var dir = $"{path}/Contents/Resources/Data/Managed";
                if (Directory.Exists(dir))
                {
                    return dir;
                }
            }

            foreach (var di in new DirectoryInfo(path).GetDirectories())
            {
                if ((di.Attributes & System.IO.FileAttributes.ReparsePoint) != 0)
                    continue;

                var dir = di.FullName;
                if (dir.EndsWith("Managed"))
                {
                    if (File.Exists(Path.Combine(dir, "Assembly-CSharp.dll")) || File.Exists(Path.Combine(dir, "UnityEngine.dll")))
                    {
                        return dir;
                    }
                }
                var result = FindManagedFolder(dir);
                if (!string.IsNullOrEmpty(result))
                    return result;
            }

            return null;
        }

        public static string FindUnityGameExecutable(string gameDirectory)
        {
            if (!Directory.Exists(gameDirectory)) return null;

            if (gameDirectory.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
            {
                return FindMacOSAppExecutable(gameDirectory);
            }
            else
            {
                foreach (var file in Directory.GetFiles(gameDirectory, "*", SearchOption.TopDirectoryOnly))
                {
                    var fileName = Path.GetFileName(file);

                    if (fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!fileName.StartsWith("UnityCrashHandler", StringComparison.OrdinalIgnoreCase) &&
                            !fileName.StartsWith("UnityPlayer", StringComparison.OrdinalIgnoreCase))
                        {
                            return file;
                        }
                    }

                    if (fileName.EndsWith(".x86_64", StringComparison.OrdinalIgnoreCase) ||
                        fileName.EndsWith(".x86", StringComparison.OrdinalIgnoreCase))
                    {
                        return file;
                    }

                    if (!fileName.Contains(".") && IsExecutableOnLinux(file))
                    {
                        return file;
                    }
                }
            }

            return null;
        }

        public static string FindMacOSAppExecutable(string appPath)
        {
            if (!Directory.Exists(appPath))
            {
                Log.Print($"Directory {appPath} does not exist");
                return null;
            }

            var macosPath = Path.Combine(appPath, "Contents/MacOS");
            if (!Directory.Exists(macosPath))
            {
                Log.Print($"Directory {macosPath} does not exist");
                return null;
            }

            var files = Directory.GetFiles(macosPath);

            foreach (var file in files)
            {
                var fileName = Path.GetFileName(file);

                if (fileName.EndsWith(".dylib", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (IsExecutableOnMacOS(file))
                    return file;
            }

            if (files.Length > 0)
            {
                Log.Print("List of Contents/MacOS/ files:");
                Log.Print(string.Join("\n", files.Select(Path.GetFileName)));
            }
            return null;
        }

        public static bool IsExecutableOnLinux(string filePath)
        {
            try
            {
                using var fs = File.OpenRead(filePath);
                var buffer = new byte[4];
                if (fs.Read(buffer, 0, 4) < 4) return false;

                return buffer[0] == 0x7F && buffer[1] == 0x45 &&
                       buffer[2] == 0x4C && buffer[3] == 0x46;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsExecutableOnMacOS(string filePath)
        {
            try
            {
                using var fs = File.OpenRead(filePath);
                var buffer = new byte[4];
                if (fs.Read(buffer, 0, 4) < 4) return false;

                uint magic = BitConverter.ToUInt32(buffer, 0);
                return magic == 0xFEEDFACE || magic == 0xFEEDFACF ||
                       magic == 0xCAFEBABE || magic == 0xBEBAFECA;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsDirty(ModuleDefMD assembly)
        {
            return assembly.Types.FirstOrDefault(x => x.FullName == typeof(Marks.IsDirty).FullName || x.Name == typeof(UnityModManager).Name) != null;
        }

        public static void MakeDirty(ModuleDefMD assembly)
        {
            var moduleDef = ModuleDefMD.Load(typeof(Marks.IsDirty).Module);
            var typeDef = moduleDef.Types.FirstOrDefault(x => x.FullName == typeof(Marks.IsDirty).FullName);
            moduleDef.Types.Remove(typeDef);
            assembly.Types.Add(typeDef);
        }

        public static bool LinuxFileIs64Bit(string path)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
            using var reader = new BinaryReader(fs);

            if (fs.Length < 5)
                throw new Exception($"File too small: {path}");

            byte[] header = reader.ReadBytes(5);

            if (header[0] == 0x7F && header[1] == 0x45 &&
                header[2] == 0x4C && header[3] == 0x46)
            {
                return header[4] == 2;
            }

            throw new Exception($"Not a valid ELF file: {path}");
        }

        public enum MachineType : ushort
        {
            IMAGE_FILE_MACHINE_UNKNOWN = 0x0,
            IMAGE_FILE_MACHINE_AM33 = 0x1d3,
            IMAGE_FILE_MACHINE_AMD64 = 0x8664,
            IMAGE_FILE_MACHINE_ARM = 0x1c0,
            IMAGE_FILE_MACHINE_EBC = 0xebc,
            IMAGE_FILE_MACHINE_I386 = 0x14c,
            IMAGE_FILE_MACHINE_IA64 = 0x200,
            IMAGE_FILE_MACHINE_M32R = 0x9041,
            IMAGE_FILE_MACHINE_MIPS16 = 0x266,
            IMAGE_FILE_MACHINE_MIPSFPU = 0x366,
            IMAGE_FILE_MACHINE_MIPSFPU16 = 0x466,
            IMAGE_FILE_MACHINE_POWERPC = 0x1f0,
            IMAGE_FILE_MACHINE_POWERPCFP = 0x1f1,
            IMAGE_FILE_MACHINE_R4000 = 0x166,
            IMAGE_FILE_MACHINE_SH3 = 0x1a2,
            IMAGE_FILE_MACHINE_SH3DSP = 0x1a3,
            IMAGE_FILE_MACHINE_SH4 = 0x1a6,
            IMAGE_FILE_MACHINE_SH5 = 0x1a8,
            IMAGE_FILE_MACHINE_THUMB = 0x1c2,
            IMAGE_FILE_MACHINE_WCEMIPSV2 = 0x169,
        }

        private static MachineType GetDllMachineType(string dllPath)
        {
            // See http://www.microsoft.com/whdc/system/platform/firmware/PECOFF.mspx
            // Offset to PE header is always at 0x3C.
            // The PE header starts with "PE\0\0" =  0x50 0x45 0x00 0x00,
            // followed by a 2-byte machine type field (see the document above for the enum).
            //
            FileStream fs = new FileStream(dllPath, FileMode.Open, FileAccess.Read);
            BinaryReader br = new BinaryReader(fs);
            fs.Seek(0x3c, SeekOrigin.Begin);
            Int32 peOffset = br.ReadInt32();
            fs.Seek(peOffset, SeekOrigin.Begin);
            UInt32 peHead = br.ReadUInt32();

            if (peHead != 0x00004550) // "PE\0\0", little-endian
                throw new Exception("Can't find PE header");

            MachineType machineType = (MachineType)br.ReadUInt16();
            br.Close();
            fs.Close();
            return machineType;
        }

        public static bool? WindowsFileIs64Bit(string dllPath)
        {
            try
            {
                switch (GetDllMachineType(dllPath))
                {
                    case MachineType.IMAGE_FILE_MACHINE_AMD64:
                    case MachineType.IMAGE_FILE_MACHINE_IA64:
                        return true;
                    case MachineType.IMAGE_FILE_MACHINE_I386:
                        return false;
                    default:
                        return null;
                }
            }
            catch (Exception e)
            {
                Log.Print(e.ToString());
                Log.Print($"Unable to determine the bitness of {dllPath}");
                return null;
            }
        }

        //[DllImport("libc", SetLastError = true)]
        //private static extern int chmod(string pathname, uint mode);

        //[DllImport("libc", SetLastError = true)]
        //private static extern int chmod(byte[] pathname, uint mode);

        //public static bool MakeExecutable(string filePath)
        //{
        //    byte[] bytes = System.Text.Encoding.UTF8.GetBytes(filePath + "\0");

        //    uint mode = 0x01C0 | 0x0020 | 0x0008 | 0x0004 | 0x0001;  // 755

        //    int result = chmod(bytes, mode);
        //    if (result != 0)
        //    {
        //        int errno = Marshal.GetLastWin32Error();
        //        Log.Print($"chmod exited with error, errno = {errno}");
        //        return false;
        //    }
        //    return true;
        //}
    }
}
