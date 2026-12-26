using System.IO;
using System.Reflection;

namespace YMM43D.Graphics
{
    public static class ShaderLibrary
    {
        private static readonly Assembly Core = typeof(ShaderLibrary).Assembly;

        public static byte[] Load(Assembly assembly, string name)
        {
            using var stream = Open(assembly, name) ?? Open(Core, name)
                ?? throw new InvalidOperationException(
                    $"シェーダー {name}.cso が {assembly.GetName().Name} にも YMM43D にも入っていません。"
                    + "csproj の EmbeddedResource を確かめてください。");

            var bytecode = new byte[stream.Length];
            stream.ReadExactly(bytecode);

            return bytecode;
        }

        private static Stream? Open(Assembly assembly, string name)
        {
            foreach (var resource in assembly.GetManifestResourceNames())
            {
                if (resource.EndsWith($".Shaders.{name}.cso", StringComparison.Ordinal))
                    return assembly.GetManifestResourceStream(resource);
            }

            return null;
        }
    }
}
