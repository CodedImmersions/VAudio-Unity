using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
#if NET8_0_OR_GREATER
using System.Runtime.Loader;
#endif

#if UNITY_6000_5_OR_NEWER
using UnityEngine.Assemblies;
#endif

namespace VAudioUnity.Editor.PluginManager.Core
{
    public static class AssemblyTypeParser
    {
        private const short PeHeader = 0x5A4D;
        private const uint ElfHeader = 0x464C457F;

        private const uint Macho32Le = 0xFEEDFACE;
        private const uint Macho32Be = 0xCEFAEDFE;
        private const uint Macho64Le = 0xFEEDFACF;
        private const uint Macho64Be = 0xCFFAEDFE;

        private const uint MachoUniversalBe = 0xBEBAFECA;
        private const uint MachoUniversalLe = 0xCAFEBABE;
        private const uint MachoUniversal64Be = 0xBFBACEFA;
        private const uint MachoUniversal64Le = 0xCAFEBABF;
        private static readonly byte[] NativeDevMarker = Encoding.ASCII.GetBytes("vaudio-debug-window");
        private static readonly int[] NativeDevMarkerPrefix = BuildPrefixTable(NativeDevMarker);
        private static readonly byte[] NativeScanBuffer = new byte[8192];

        public static VAudioAssembly ParseAssembly(string path)
        {
            var assembly = new VAudioAssembly
            {
                Platform = AssemblyPlatform.Unknown,
                Architecture = AssemblyArchitecture.Unknown,
                Type = AssemblyType.Unknown,
                Path = path
            };

            using var stream = File.OpenRead(path);
            using var reader = new BinaryReader(stream);

            var winHeader = reader.ReadInt16();
            if (winHeader == PeHeader)
            {
                ParsePe(stream, path, ref assembly);
            }
            else
            {
                stream.Seek(0, SeekOrigin.Begin);
                var header = reader.ReadUInt32();
                switch (header)
                {
                    case ElfHeader:
                        ParseElf(stream, ref assembly);
                        break;

                    case Macho32Le:
                    case Macho32Be:
                        assembly.Platform = AssemblyPlatform.MacOS;
                        assembly.Architecture = AssemblyArchitecture.X86;
                        break;

                    case Macho64Le:
                    case Macho64Be:
                        assembly.Platform = AssemblyPlatform.MacOS;
                        assembly.Architecture = AssemblyArchitecture.X64;
                        break;

                    case MachoUniversalBe:
                    case MachoUniversalLe:
                    case MachoUniversal64Be:
                    case MachoUniversal64Le:
                        assembly.Platform = AssemblyPlatform.MacOS;
                        assembly.Architecture = AssemblyArchitecture.AnyCPU;
                        break;

                    default:
                        Debug.LogWarning($"Assembly '{path}' could not be automatically detected. Header: {header:X8}");
                        return assembly;
                }
            }

            if (assembly.Platform != AssemblyPlatform.DotNet && assembly.Platform != AssemblyPlatform.Unknown)
                assembly.Type = DetectNativeDevOrProd(path, assembly.Platform);

            if (VAPluginSettings.instance.VerboseLogging)
                Debug.Log(
                    $"Platform: {assembly.Platform.ToString()}, Arch: {assembly.Architecture.ToString()}, Type: {assembly.Type.ToString()}\nPath: {assembly.Path}");

            return assembly;
        }

        private static AssemblyType DetectNativeDevOrProd(string path, AssemblyPlatform platform)
        {
            return platform switch
            {
                AssemblyPlatform.Windows => ContainsAscii(path, NativeDevMarker, NativeDevMarkerPrefix)
                    ? AssemblyType.Dev
                    : AssemblyType.Production,
                AssemblyPlatform.MacOS => ContainsAscii(path, NativeDevMarker, NativeDevMarkerPrefix)
                    ? AssemblyType.Dev
                    : AssemblyType.Production,
                AssemblyPlatform.Linux => ContainsAscii(path, NativeDevMarker, NativeDevMarkerPrefix)
                    ? AssemblyType.Dev
                    : AssemblyType.Production,
                AssemblyPlatform.Android => AssemblyType.Production, //no dev plugin for Android

                _ => AssemblyType.Unknown
            };
        }

        private static bool ContainsAscii(string path, byte[] needle, int[] prefixTable)
        {
            using var stream = File.OpenRead(path);
            var matched = 0;
            lock (NativeScanBuffer)
            {
                int bytesRead;
                while ((bytesRead = stream.Read(NativeScanBuffer, 0, NativeScanBuffer.Length)) > 0)
                    for (var i = 0; i < bytesRead; i++)
                    {
                        while (matched > 0 && NativeScanBuffer[i] != needle[matched])
                            matched = prefixTable[matched - 1];
                        if (NativeScanBuffer[i] == needle[matched]) matched++;
                        if (matched == needle.Length) return true;
                    }
            }

            return false;
        }

        private static int[] BuildPrefixTable(byte[] pattern)
        {
            var prefixTable = new int[pattern.Length];
            var matched = 0;
            for (var i = 1; i < pattern.Length; i++)
            {
                while (matched > 0 && pattern[i] != pattern[matched]) matched = prefixTable[matched - 1];
                if (pattern[i] == pattern[matched]) matched++;
                prefixTable[i] = matched;
            }

            return prefixTable;
        }

        private static void ParsePe(Stream stream, string path, ref VAudioAssembly assembly)
        {
            stream.Seek(0x3C, SeekOrigin.Begin);
            var offset = new BinaryReader(stream).ReadInt32();
            stream.Seek(offset, SeekOrigin.Begin);

            var br = new BinaryReader(stream);
            if (br.ReadUInt32() != 0x00004550)
            {
                Debug.LogWarning($"'{path}' has an MZ header, but no valid PE signature. Make sure the SDK is signed.");
                return;
            }

            var machine = br.ReadUInt16();
            br.ReadUInt16(); //numberOfSections, unused
            br.ReadBytes(12);
            br.ReadUInt16(); //sizeOfOptionalHeader, unused
            br.ReadUInt16();

            var optionalHeaderStart = stream.Position;
            var magic = br.ReadUInt16();
            var isPe32Plus = magic == 0x20B;

            assembly.Architecture = machine switch
            {
                0x014c => AssemblyArchitecture.X86,
                0x8664 => AssemblyArchitecture.X64,
                0xAA64 => AssemblyArchitecture.ARM64,
                0x01c4 => AssemblyArchitecture.ARM32,
                _ => AssemblyArchitecture.Unknown
            };

            var dataDirStart = optionalHeaderStart + (isPe32Plus ? 112 : 96);
            var clrDirEntry = dataDirStart + 14 * 8;

            stream.Seek(clrDirEntry, SeekOrigin.Begin);
            var clrHeaderRva = br.ReadUInt32();
            var clrHeaderSize = br.ReadUInt32();
            var isManaged = clrHeaderRva != 0 && clrHeaderSize != 0;
            assembly.Platform = isManaged ? AssemblyPlatform.DotNet : AssemblyPlatform.Windows;

            if (isManaged)
            {
                assembly.Architecture = isPe32Plus ? assembly.Architecture : AssemblyArchitecture.AnyCPU;
                assembly.Type = DetectManagedDevOrProd(path);
            }
        }

        private static void ParseElf(Stream stream, ref VAudioAssembly assembly)
        {
            var br = new BinaryReader(stream);

            stream.Seek(4, SeekOrigin.Begin);
            var eiClass = br.ReadByte();
            var is64 = eiClass == 2;

            stream.Seek(18, SeekOrigin.Begin);
            var machine = br.ReadUInt16();

            assembly.Architecture = (eiClass, machine) switch
            {
                (1, 0x28) => AssemblyArchitecture.ARM32,
                (2, 0xB7) => AssemblyArchitecture.ARM64,
                (1, 0x03) => AssemblyArchitecture.X86,
                (2, 0x3E) => AssemblyArchitecture.X64,
                _ => AssemblyArchitecture.Unknown
            };

            long shoffOffset = is64 ? 0x28 : 0x20;
            long shentsizeOffset = is64 ? 0x3A : 0x2E;
            long shnumOffset = is64 ? 0x3C : 0x30;
            long shstrndxOffset = is64 ? 0x3E : 0x32;

            stream.Seek(shoffOffset, SeekOrigin.Begin);
            var shoff = is64 ? (long)br.ReadUInt64() : br.ReadUInt32();
            stream.Seek(shentsizeOffset, SeekOrigin.Begin);
            var shentsize = br.ReadUInt16();
            stream.Seek(shnumOffset, SeekOrigin.Begin);
            var shnum = br.ReadUInt16();
            stream.Seek(shstrndxOffset, SeekOrigin.Begin);
            var shstrndx = br.ReadUInt16();

            var shstrtabHeaderOffset = shoff + shstrndx * shentsize;
            var shstrtabDataOffset = ReadElfSectionOffset(br, stream, shstrtabHeaderOffset, is64);

            var isAndroid = false;
            for (var i = 0; i < shnum; i++)
            {
                stream.Seek(shoff + i * shentsize, SeekOrigin.Begin);
                var nameIdx = br.ReadUInt32();

                stream.Seek(shstrtabDataOffset + nameIdx, SeekOrigin.Begin);
                if (ReadNullTerminatedAsciiEquals(br, ".note.android.ident"))
                {
                    isAndroid = true;
                    break;
                }
            }

            assembly.Platform = isAndroid ? AssemblyPlatform.Android : AssemblyPlatform.Linux;
        }

        private static long ReadElfSectionOffset(BinaryReader br, Stream stream, long headerOffset, bool is64)
        {
            stream.Seek(headerOffset + (is64 ? 24 : 16), SeekOrigin.Begin);
            return is64 ? (long)br.ReadUInt64() : br.ReadUInt32();
        }

        private static AssemblyType DetectManagedDevOrProd(string path)
        {
            try
            {
#if NET8_0_OR_GREATER
                var loadContext = new AssemblyLoadContext($"VAudioAssemblyProbe-{Guid.NewGuid():N}", true);
                try
                {
                    using var stream = File.OpenRead(path);
                    return DetectManagedDevOrProd(loadContext.LoadFromStream(stream));
                }
                finally
                {
                    loadContext.Unload();
                }
#else
                var file = File.ReadAllBytes(path);
#if UNITY_6000_5_OR_NEWER
                var assembly = UnityEngine.Assemblies.CurrentAssemblies.LoadFromBytes(file);
#else
                var assembly = Assembly.Load(file);
#endif
                return DetectManagedDevOrProd(assembly);
#endif
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Could not reflect managed assembly '{path}': {e.Message}");
                return AssemblyType.Unknown;
            }
        }

        private static AssemblyType DetectManagedDevOrProd(Assembly assembly)
        {
            var sdkConstants = assembly.GetType("vaudio.VercidiumAudio", false);
            var productionField = sdkConstants?.GetField("IsProduction",
                BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
            if (productionField?.IsLiteral == true && productionField.FieldType == typeof(bool) &&
                productionField.GetRawConstantValue() is bool isProduction)
                return isProduction ? AssemblyType.Production : AssemblyType.Dev;

            var attribute = assembly.GetCustomAttribute<AssemblyConfigurationAttribute>();

            if (attribute is not { Configuration: "Production" or "Release" or "Debug" }) return AssemblyType.Unknown;
            return attribute.Configuration == "Production" ? AssemblyType.Production : AssemblyType.Dev;
        }

        private static bool ReadNullTerminatedAsciiEquals(BinaryReader br, string expected)
        {
            var matches = true;
            var index = 0;
            byte value;
            while ((value = br.ReadByte()) != 0)
            {
                if (index >= expected.Length || value != expected[index]) matches = false;
                index++;
            }

            return matches && index == expected.Length;
        }
    }
}