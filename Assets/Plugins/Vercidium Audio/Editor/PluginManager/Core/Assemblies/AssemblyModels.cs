using System;

namespace VAudioUnity.Editor.PluginManager.Core
{
    [Serializable]
    public struct VAudioAssembly : IEquatable<VAudioAssembly>
    {
        public string Path { get; set; }
        public AssemblyPlatform Platform { get; set; }
        public AssemblyArchitecture Architecture { get; set; }
        public AssemblyType Type { get; set; }

        public bool Equals(VAudioAssembly other)
        {
            return Path == other.Path && Platform == other.Platform && Architecture == other.Architecture &&
                   Type == other.Type;
        }

        public override bool Equals(object obj)
        {
            return obj is VAudioAssembly other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(Path, (int)Platform, (int)Architecture, (int)Type);
        }
    }

    public enum AssemblyPlatform
    {
        Unknown,
        Windows,
        MacOS,
        Linux,
        Android,
        DotNet
    }

    public enum AssemblyArchitecture
    {
        Unknown,
        X86,
        X64,
        ARM32,
        ARM64,
        AnyCPU
    }

    public enum AssemblyType
    {
        Unknown,
        Production,
        Dev
    }
}