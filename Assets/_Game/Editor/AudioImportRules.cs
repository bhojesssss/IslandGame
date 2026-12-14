using UnityEditor;
using UnityEngine;

/// <summary>
/// Import settings for the generated sounds in Resources/Audio, applied every time a file is (re)imported:
/// music and ambience stream from disk as Vorbis, jingles stay compressed in memory, short effects are
/// decompressed on load so they play instantly. Everything is mono (the game plays all sound in 2D).
/// </summary>
class AudioImportRules : AssetPostprocessor
{
    const string Folder = BuilderUtil.Root + "/Resources/Audio/";

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(Folder)) return;
        var importer = (AudioImporter)assetImporter;
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);

        importer.forceToMono = true;
        var settings = importer.defaultSampleSettings;
        if (file.StartsWith("bgm_") || file.StartsWith("amb_"))
        {
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            importer.loadInBackground = true;
        }
        else if (file.StartsWith("jingle_"))
        {
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
        }
        else
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.ADPCM;
        }
        importer.defaultSampleSettings = settings;
    }
}
