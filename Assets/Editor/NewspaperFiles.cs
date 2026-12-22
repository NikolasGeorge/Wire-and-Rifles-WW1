using UnityEditor;
using UnityEngine;

// Files dropped into Resources/Newspaper need no import settings by hand:
// pictures keep their own shape (by default Unity squeezes them to a power of
// two), music is streamed. Only the first import; changes made later stay.
public class NewspaperFiles : AssetPostprocessor
{
    private bool Mine => assetPath.StartsWith("Assets/Resources/Newspaper/") && assetImporter.importSettingsMissing;

    private void OnPreprocessTexture()
    {
        if (!Mine)
        {
            return;
        }

        var importer = (TextureImporter)assetImporter;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.wrapMode = TextureWrapMode.Clamp;
    }

    private void OnPreprocessAudio()
    {
        if (!Mine)
        {
            return;
        }

        var importer = (AudioImporter)assetImporter;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        settings.loadType = AudioClipLoadType.Streaming;
        settings.compressionFormat = AudioCompressionFormat.Vorbis;
        settings.quality = 0.7f;
        importer.defaultSampleSettings = settings;
    }
}
