using UnityEditor;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Configura a importação das músicas (Assets/Icaro/Resources/Musica/*): faixas longas em laço, então tocadas do
    // disco (Streaming, sem ocupar a memória inteira), comprimidas em Vorbis de boa qualidade e em estéreo. Roda sozinho
    // ao importar ou reimportar o arquivo.
    public class MusicImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Icaro/Resources/Musica/";

        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder))
                return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;
            importer.loadInBackground = true;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = settings;
        }
    }
}
