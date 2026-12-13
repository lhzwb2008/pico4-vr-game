// Import settings for the Suno music tracks: compressed in memory, loaded in the background.
using UnityEditor;
using UnityEngine;

public sealed class AudioImport : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        if (!assetPath.Contains("/Resources/Music/")) return;
        var imp = (AudioImporter)assetImporter;
        imp.forceToMono = false;
        imp.loadInBackground = true;
        var s = imp.defaultSampleSettings;
        s.loadType = AudioClipLoadType.CompressedInMemory;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.55f;
        s.preloadAudioData = true;
        imp.defaultSampleSettings = s;
    }
}
