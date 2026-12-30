using UnityEditor;
using UnityEngine;

namespace IndependenceWar.Editor
{
    /// <summary>게임 그림과 소리를 넣으면 알맞은 설정으로 들여온다.</summary>
    sealed class ArtImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        void OnPreprocessTexture()
        {
            bool ui = assetPath.StartsWith("Assets/Resources/UI/"), battle = assetPath.StartsWith("Assets/Resources/Art/Battle/");
            if (!ui && !assetPath.StartsWith("Assets/Resources/Art/")) return;
            var t = (TextureImporter)assetImporter; t.textureType = TextureImporterType.Default; t.npotScale = TextureImporterNPOTScale.None; t.wrapMode = TextureWrapMode.Clamp; t.alphaIsTransparency = assetPath.EndsWith(".png");
            t.mipmapEnabled = !ui; t.filterMode = ui ? FilterMode.Bilinear : FilterMode.Trilinear; t.maxTextureSize = battle ? 4096 : 2048; t.textureCompression = ui || battle ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var a = (AudioImporter)assetImporter; bool music = assetPath.Contains("/Music/"); var s = a.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .8f; a.defaultSampleSettings = s;
        }
    }
}
