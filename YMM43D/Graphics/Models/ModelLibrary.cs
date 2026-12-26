using System.Diagnostics;
using System.IO;

namespace YMM43D.Graphics.Models
{
    public static class ModelLibrary
    {
        private const int MaxModels = 8;
        private const int MaxImages = 32;
        private const int MaxRadiance = 2;

        private static readonly FileCache<ModelData> models = new(MaxModels, path => Try("3Dモデル", path, Load));
        private static readonly FileCache<ModelImage> images = new(MaxImages, path => Try("画像", path, ModelImageDecoder.DecodeFile));
        private static readonly FileCache<RadianceImage> radiances = new(MaxRadiance, path => Try("画像", path, one => RadianceImage.Decode(File.ReadAllBytes(one))));

        public static bool IsSupported(string? path)
            => Path.GetExtension(path ?? string.Empty).ToLowerInvariant()
                is ".obj" or ".gltf" or ".glb" or ".vrm" or ".fbx" or ".vrma" or ".pmx" or ".vmd";

        public static ModelData? Find(string? path) => IsSupported(path) ? models.Find(path) : null;

        public static ModelImage? FindImage(string? path) => images.Find(path);

        public static RadianceImage? FindRadiance(string? path) => radiances.Find(path);

        public static ModelData Load(string path) => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".obj" => ObjModelLoader.Load(path),
            ".gltf" or ".glb" or ".vrm" or ".vrma" => GltfModelLoader.Load(path),
            ".fbx" => FbxModelLoader.Load(path),
            ".pmx" => PmxModelLoader.Load(path),
            ".vmd" => VmdMotionLoader.Load(path),
            var other => throw new NotSupportedException($"{other} は読み込めません。obj / gltf / glb / vrm / vrma / fbx / pmx / vmd を選んでください。"),
        };

        private static T? Try<T>(string kind, string path, Func<string, T> load) where T : class
        {
            try
            {
                return load(path);
            }
            catch (Exception error)
            {
                Trace.TraceError($"[YMM43D] {kind} {path} を読み込めませんでした。{error.Message}");
                return null;
            }
        }
    }
}