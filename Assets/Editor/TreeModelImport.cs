// Ustawienia importu modeli drzew i kamieni z Meshy (Assets/Resources/Trees i Rocks).
//
// [propozycja Claude] Gracz wrzuca do folderu gatunku pary .fbx + .png. Gra przerabia model przy starcie
// (VegetationView.Models.cs, VegetationView.RockModels.cs), więc potrzebuje odczytu siatki i pikseli tekstury. Materiałów z modelu nie bierzemy:
// kolory daje gra. Te ustawienia nakładają się same przy imporcie, bez klikania w Inspektorze.

using UnityEditor;

namespace Osada.EditorTools
{
    sealed class TreeModelImport : AssetPostprocessor
    {
        const string Trees = "Assets/Resources/Trees/", Rocks = "Assets/Resources/Rocks/";

        bool Ours => assetPath.StartsWith(Trees) || assetPath.StartsWith(Rocks);

        void OnPreprocessModel()
        {
            if (!Ours)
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
            if (!Ours)
                return;
            var importer = (TextureImporter)assetImporter;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
        }
    }
}
