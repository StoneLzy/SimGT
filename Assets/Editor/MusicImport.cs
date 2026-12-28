using UnityEditor;
using UnityEngine;
namespace SimGT.Editor
{
    public sealed class MusicImport:AssetPostprocessor
    {
        void OnPreprocessAudio(){
            bool score=assetPath.StartsWith("Assets/Resources/Score400/",System.StringComparison.Ordinal)
                    &&assetPath.EndsWith(".ogg",System.StringComparison.OrdinalIgnoreCase);
            if(!score&&assetPath!="Assets/Resources/Audio/HarbourRun.wav")return;
            var audio=(AudioImporter)assetImporter;
            var format=audio.defaultSampleSettings;
            format.loadType=AudioClipLoadType.CompressedInMemory;
            format.compressionFormat=AudioCompressionFormat.Vorbis;
            format.sampleRateSetting=AudioSampleRateSetting.PreserveSampleRate;
            format.quality=.74f;
            format.preloadAudioData=true;
            audio.defaultSampleSettings=format;
            audio.forceToMono=false;
            audio.loadInBackground=true;
            audio.ambisonic=false;
        }
    }
}
