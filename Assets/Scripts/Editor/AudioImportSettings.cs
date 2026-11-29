using UnityEditor;
using UnityEngine;

namespace CastleOfTheD20.EditorTools
{
    /// <summary>
    /// Import settings for the recorded audio under <c>Assets/Resources/Audio</c>, applied once when a clip is first
    /// imported (later hand edits in the Inspector stay): speech is mono at 22 kHz and stays compressed in memory,
    /// short effects are mono and decompressed on load, ambience loops stay compressed. Keeps the WebGL build small.
    /// </summary>
    public class AudioImportSettings : AssetPostprocessor
    {
        private const string Root = "Assets/Resources/Audio/";
        private const string Marker = "cod-audio-v1";

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.OrdinalIgnoreCase)) return;
            AudioImporter importer = (AudioImporter)assetImporter;
            if (importer.userData == Marker) return;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;

            if (assetPath.Contains("/Voice/"))
            {
                importer.forceToMono = true;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.quality = 0.45f;
                settings.sampleRateSetting = AudioSampleRateSetting.OverrideSampleRate;
                settings.sampleRateOverride = 22050;
            }
            else if (assetPath.Contains("/Ambience/"))
            {
                importer.forceToMono = false;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.quality = 0.35f;
            }
            else
            {
                importer.forceToMono = true;
                settings.loadType = AudioClipLoadType.DecompressOnLoad;
                settings.quality = 0.6f;
            }

            importer.defaultSampleSettings = settings;
            importer.loadInBackground = false;
            importer.userData = Marker;
        }
    }
}
