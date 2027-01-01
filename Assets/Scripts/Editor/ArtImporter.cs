using UnityEditor;
using UnityEngine;

namespace IndependenceWar.Editor
{
    /// <summary>게임 그림과 소리를 넣으면 알맞은 설정으로 들여온다.</summary>
    sealed class ArtImporter : AssetPostprocessor
    {
        public override uint GetVersion() => 3;

        void OnPreprocessTexture()
        {
            bool cursor = assetPath.StartsWith("Assets/Resources/UI/Cursor/");
            if (cursor || assetPath.StartsWith("Assets/Icon/"))
            {
                var x = (TextureImporter)assetImporter; x.textureType = cursor ? TextureImporterType.Cursor : TextureImporterType.Default; x.npotScale = TextureImporterNPOTScale.None; x.alphaIsTransparency = true;
                x.isReadable = cursor; x.mipmapEnabled = false; x.textureCompression = TextureImporterCompression.Uncompressed; return;
            }
            bool ui = assetPath.StartsWith("Assets/Resources/UI/"), battle = assetPath.StartsWith("Assets/Resources/Art/Battle/"), small = !ui || assetPath.Contains("/ico_"); // 여러 크기로 줄여 쓰는 그림은 줄인 판을 함께 만든다
            if (!ui && !assetPath.StartsWith("Assets/Resources/Art/")) return;
            var t = (TextureImporter)assetImporter; t.textureType = TextureImporterType.Default; t.npotScale = TextureImporterNPOTScale.None; t.wrapMode = TextureWrapMode.Clamp; t.alphaIsTransparency = assetPath.EndsWith(".png");
            t.mipmapEnabled = small; t.filterMode = small ? FilterMode.Trilinear : FilterMode.Bilinear; t.maxTextureSize = battle ? 4096 : 2048; t.textureCompression = ui || battle ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith("Assets/Resources/Audio/")) return;
            var a = (AudioImporter)assetImporter; bool music = assetPath.Contains("/Music/"); var s = a.defaultSampleSettings;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .8f; a.defaultSampleSettings = s;
        }
    }
}
