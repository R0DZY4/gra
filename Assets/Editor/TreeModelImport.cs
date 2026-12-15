// Ustawienia importu modeli drzew z Meshy (Assets/Resources/Trees).
//
// [propozycja Claude] Gracz wrzuca do folderu gatunku pary .fbx + .png. Gra przerabia model przy starcie
// (VegetationView.Models.cs), więc potrzebuje odczytu siatki i pikseli tekstury. Materiałów z modelu nie bierzemy:
// kolory daje gra. Te ustawienia nakładają się same przy imporcie, bez klikania w Inspektorze.

using UnityEditor;

namespace Osada.EditorTools
{
    sealed class TreeModelImport : AssetPostprocessor
    {
        const string Folder = "Assets/Resources/Trees/";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Folder))
                return;
            var importer = (ModelImporter)assetImporter;
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Folder))
                return;
            var importer = (TextureImporter)assetImporter;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
        }
    }
}
