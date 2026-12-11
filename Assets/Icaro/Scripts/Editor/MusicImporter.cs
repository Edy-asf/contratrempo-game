using UnityEditor;
using UnityEngine;

namespace Icaro.EditorTools
{
    // Configura a importação das músicas (Assets/Icaro/Resources/Musica/*): faixas longas em laço, então tocadas do
    // disco (Streaming, sem ocupar a memória inteira), comprimidas em Vorbis de boa qualidade e em estéreo. Os trechos
    // das músicas dos chefes (Musica/Chefes/*, BossMusic) ficam comprimidos na memória e já carregados, porque são
    // agendados na virada do compasso (PlayScheduled) e um trecho tocado do disco atrasaria. Roda sozinho ao importar
    // ou reimportar o arquivo. Os trechos das músicas em etapas (Musica/<bioma>/Etapas/*, StagedMusic) também.
    public class MusicImporter : AssetPostprocessor
    {
        public const string Folder = "Assets/Icaro/Resources/Musica/";

        // Mudar este número faz o Unity reimportar as músicas com as regras daqui (2: os trechos das etapas tinham
        // entrado em Streaming, importados antes da regra das Etapas)
        public override uint GetVersion() => 2;

        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder))
                return;
            var importer = (AudioImporter)assetImporter;
            importer.forceToMono = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            // trechos das músicas em etapas (Musica/<bioma>/Etapas/*, StagedMusic) também são agendados na virada
            bool boss = assetPath.Replace('\\', '/').StartsWith(Folder + "Chefes/") ||
                        assetPath.Replace('\\', '/').Contains("/Etapas/");
            importer.loadInBackground = !boss;
            if (boss)
                settings.preloadAudioData = true;
            settings.loadType = boss ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.7f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = settings;
        }
    }
}
