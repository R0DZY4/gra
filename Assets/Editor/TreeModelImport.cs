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
        const string Trees = "Assets/Resources/Trees/", Rocks = "Assets/Resources/Rocks/", Props = "Assets/Resources/Props/",
                     Bushes = "Assets/Resources/Bushes/", Plants = "Assets/Resources/Plants/";

        bool Ours => assetPath.StartsWith(Trees) || assetPath.StartsWith(Rocks) || assetPath.StartsWith(Props)
                     || assetPath.StartsWith(Bushes) || assetPath.StartsWith(Plants);

        void OnPreprocessModel()
        {
            if (!Ours)
                return;
            var importer = (ModelImporter)assetImporter;
            importer.isReadable = true;
            // Model bez tekstury (paczka Quaternius) ma części opisane nazwami materiałów, więc są potrzebne.
            importer.materialImportMode = System.IO.File.Exists(System.IO.Path.ChangeExtension(assetPath, ".png"))
                ? ModelImporterMaterialImportMode.None : ModelImporterMaterialImportMode.ImportStandard;
            importer.importNormals = ModelImporterNormals.Calculate;   // gra i tak liczy własne, płaskie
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
