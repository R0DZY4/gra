// Rysuje roślinność: drzewa iglaste i liściaste (decyzja gracza) oraz krzaki.
// Na razie to proste, kanciaste bryły (decyzja gracza: proste bryły):
//   - iglaste (świerk): krótki pień i pięć pięter igliwia jedno nad drugim, ciemna zieleń,
//   - liściaste (dąb, buk, olcha): wyższy pień, konary i korona z wielu nieregularnych brył, jaśniejsza zieleń,
//   - (decyzja gracza 2026-12-11) każdy gatunek drzewa ma 3 wersje kształtu, a korony nie są jednolite:
//     bryły mają różne odcienie, wierzch jest jaśniejszy, a każde drzewo ma trochę inny odcień (VegetationWind.hlsl),
//   - krzaki (decyzja gracza 2026-12-11: więcej rodzajów i rozmiarów): leszczyna, głóg i dzika róża z kwiatami,
//     jałowiec, kosodrzewina i krzewinki na halach, podrost (młode świerki i buki) w lesie; każdy w 3 wersjach.
//   - uschnięte drzewa (decyzja gracza): nagie, złamane pnie, martwe drzewa z gołymi gałęziami,
//     przewrócone kłody (w wodzie leżą tuż pod lustrem) i pniaki; wyblakłe, szare drewno. (decyzja gracza 2026-12-11)
//     Każdy rodzaj w 3 wersjach: krzywe pnie, huby, kikuty gałęzi, mech na kłodach i pniakach, ścięte i spróchniałe pniaki.
// Gdzie rośnie jaki rodzaj drzewa, decyduje symulacja (TreeData.Kind). Krzaki to na razie tylko ozdoba widoku.
//
// Wydajność (decyzja gracza: „zoptymalizuj wszystko”) [propozycja Claude: sposób]:
//   - rośliny są podzielone na kwadraty 64 × 64 m; co klatkę rysujemy tylko kwadraty widoczne w kadrze,
//   - każda bryła ma trzy wersje: dokładną blisko kamery, prostszą dalej i bardzo prostą daleko
//     (z daleka i tak nie widać szczegółów); krzaki daleko w ogóle nie są rysowane,
//   - cienie rzucają tylko rośliny w zasięgu cieni (dalej cień i tak nie jest liczony),
//   - widoczne kopie zbieramy do wspólnych tablic i rysujemy hurtowo (po 1023 naraz).
using System.Collections.Generic;
using System.Linq;
using Osada.Simulation.Map;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Osada.View
{
    public sealed partial class VegetationView
    {
        const int PerBatch = 1023;  // limit jednego wywołania rysowania wielu kopii
        const float CellSize = 64f; // m, bok kwadratu roślin

        static readonly Color TrunkColor = new Color32(82, 64, 50, 255);
        static readonly Color ConiferColor = new Color32(40, 70, 46, 255);
        static readonly Color SnowDust = new Color32(226, 232, 240, 255);   // śnieg na koronach
        static readonly Color DeciduousColor = new Color32(76, 108, 48, 255);
        static readonly Color WillowColor = new Color32(104, 124, 78, 255);   // wierzba: srebrzysta, szarawa zieleń
        static readonly Color AlderColor = new Color32(54, 82, 42, 255);      // olcha: ciemna zieleń
        static readonly Color BirchBarkColor = new Color32(222, 220, 208, 255); // brzoza: biała kora
        static readonly Color BirchMarkColor = new Color32(46, 44, 42, 255);    // czarne plamy na korze
        static readonly Color BirchLeafColor = new Color32(124, 150, 66, 255);  // jasna, żółtawa zieleń
        static readonly Color SolitaryColor = new Color32(84, 114, 50, 255);  // samotne drzewo na łące: pełne słońce, jaśniejsze
        // [decyzja gracza 2026-12-13] Buk, jesion i klon w lesie liściastym. [kolory: propozycja Claude]
        static readonly Color BeechBarkColor = new Color32(150, 148, 138, 255); // buk: gładka, jasnoszara kora
        static readonly Color BeechLeafColor = new Color32(86, 118, 44, 255);   // buk: świeża, soczysta zieleń
        static readonly Color AshBarkColor = new Color32(108, 102, 90, 255);    // jesion: szarawa kora
        static readonly Color AshLeafColor = new Color32(112, 136, 66, 255);    // jesion: jasne, przewiewne listowie
        static readonly Color MapleLeafColor = new Color32(68, 100, 42, 255);   // klon: gęsta, ciemniejsza zieleń
        static readonly Color BushColor = new Color32(96, 126, 58, 255);
        static readonly Color JuniperColor = new Color32(86, 118, 90, 255);   // jałowiec: sinawa zieleń
        // [propozycja Claude] Nowe krzaki (decyzja gracza 2026-12-11: więcej rodzajów).
        static readonly Color HawthornColor = new Color32(80, 106, 52, 255);   // głóg, tarnina: ciemniejsza, oliwkowa zieleń
        static readonly Color HawthornFlower = new Color32(236, 234, 224, 255); // białe kwiaty
        static readonly Color RoseColor = new Color32(90, 116, 58, 255);       // dzika róża
        static readonly Color RoseFlower = new Color32(228, 162, 180, 255);    // różowe kwiaty
        static readonly Color DwarfPineColor = new Color32(56, 88, 54, 255);   // kosodrzewina: ciemne igły
        static readonly Color HeathShrubColor = new Color32(108, 128, 62, 255); // krzewinki (borówki) na hali
        static readonly Color SaplingLeafColor = new Color32(92, 128, 54, 255); // młody buk: jasna zieleń
        static readonly Color StoneColor = new Color32(138, 134, 124, 255);   // kamień na łące: jasnoszary
        static readonly Color MossyColor = new Color32(98, 104, 84, 255);     // głaz w lesie: szary z mchem
        static readonly Color OutcropColor = new Color32(128, 122, 112, 255); // skałka: ciepła szarość
        // Skałki z tej samej skały co góry mapy [decyzja gracza]: granit szary, wapień jasny, piaskowiec ciepły.
        static Color OutcropColorOf(Bedrock rock) => rock switch
        {
            Bedrock.Granite => new Color32(116, 118, 122, 255),
            Bedrock.Limestone => new Color32(178, 176, 166, 255),
            Bedrock.Sandstone => new Color32(140, 124, 100, 255),
            _ => OutcropColor
        };
        static readonly Color ErraticColor = new Color32(120, 118, 108, 255); // głaz narzutowy: szary, z porostami
        static readonly Color PebbleColor = new Color32(146, 142, 132, 255);  // kamyki: jasne
        static readonly Color PebbleDarkColor = new Color32(112, 108, 100, 255); // kamyki: ciemniejsze
        // [propozycja Claude] Uschnięte drzewo: wyblakłe, srebrzystoszare drewno bez kory, a przy wodzie,
        // na złamaniach i w środku pniaka ciemne, mokre i omszałe.
        static readonly Color DeadWoodColor = new Color32(128, 120, 106, 255);
        static readonly Color WetWoodColor = new Color32(62, 58, 44, 255);
        static readonly Color MossColor = new Color32(88, 108, 48, 255);   // mech na kłodach i pniakach

        // Odległości (m), do których rysujemy wersję 0, 1 i 2 bryły. Dalej rośliny nie ma.
        static readonly float[] TreeLods = { 160f, 650f, 100000f };
        static readonly float[] BushLods = { 70f, 260f };
        static readonly float[] StoneLods = { 60f, 220f };
        static readonly float[] BoulderLods = { 120f, 500f };
        static readonly float[] OutcropLods = { 250f, 1500f, 100000f };
        static readonly float[] ErraticLods = { 200f, 900f };
        static readonly float[] PebbleLods = { 45f, 110f };   // kamyki: drobne, widać je tylko z bliska
        static readonly float[] LogLods = { 90f, 400f };   // kłody i pniaki: niskie, z daleka niewidoczne

        readonly Material template;
        readonly List<Object> owned;
        readonly Mesh[][] coniferLods, deciduousLods, willowLods, alderLods, solitaryLods, birchLods, beechLods, ashLods, mapleLods; // [wersja][poziom]
        readonly Mesh[][] leafyBushLods, hawthornLods, roseLods, juniperLods, dwarfPineLods, heathLods, spruceSaplingLods, beechSaplingLods;
        readonly Mesh[] rockLods, outcropLods;
        readonly Mesh[][] snagLods, branchedLods;   // [wersja][poziom]
        Mesh[][] logLods, packLogLods, stumpLods;   // kłody z kodu i z paczki (null: brak modeli)
        readonly List<Layer> layers = new List<Layer>();
        readonly Plane[] planes = new Plane[6];

        public VegetationView(Material treeMaterial, List<Object> ownedAssets)
        {
            template = treeMaterial;
            owned = ownedAssets;
            // [decyzja gracza 2026-12-13] Drzewa z modeli Meshy (VegetationView.Models.cs); bez modeli: bryły z kodu.
            // Drugi argument: proporcje (szerokość / wysokość), w jakich AddTrees skaluje gatunek.
            // [decyzja gracza 2026-12-28] Do każdego gatunku dochodzą drzewa z paczek (VegetationView.PackTrees.cs).
            coniferLods = Together(ModelTrees("Swierk", 4.5f / 12f, BuildConifer, conifer: true), PackTrees("PaczkaSwierk", 4.5f / 12f, conifer: true));
            deciduousLods = Together(ModelTrees("Lisciaste", 7f / 10f, BuildDeciduous), PackTrees("PaczkaLisciaste", 7f / 10f));
            willowLods = Together(ModelTrees("Wierzba", 8f / 8f, BuildWillow, leafSaturation: 0.05f, strands: true), PackTrees("PaczkaWierzba", 8f / 8f));
            alderLods = ModelTrees("Olcha", 5f / 12f, BuildAlder);
            solitaryLods = Together(ModelTrees("Samotne", 12f / 11f, BuildSolitary), PackTrees("PaczkaSamotne", 12f / 11f));
            birchLods = Together(ModelTrees("Brzoza", 4.5f / 11f, BuildBirch, marks: true, leafSaturation: 0.3f), PackTrees("PaczkaBrzoza", 4.5f / 11f));
            beechLods = ModelTrees("Buk", 7.5f / 12f, BuildBeech, leafSaturation: 0.3f);
            ashLods = Together(ModelTrees("Jesion", 6.5f / 13f, BuildAsh, leafHue: 0.25f), PackTrees("PaczkaJesion", 6.5f / 13f));
            mapleLods = ModelTrees("Klon", 8f / 9.5f, BuildMaple);
            leafyBushLods = Together(TreeMeshes(BuildLeafyBush, 2), PackBushes("Lisciasty", 2.2f / 1.6f));
            hawthornLods = TreeMeshes((lod, v) => BuildFloweringBush(lod, v, 0, 2100), 2);
            roseLods = TreeMeshes((lod, v) => BuildFloweringBush(lod, v, 0.3f, 2200), 2);
            juniperLods = TreeMeshes(BuildJuniper, 2);
            dwarfPineLods = TreeMeshes(BuildDwarfPine, 2);
            heathLods = TreeMeshes(BuildHeathShrub, 2);
            spruceSaplingLods = TreeMeshes(BuildSpruceSapling, 2);
            beechSaplingLods = TreeMeshes(BuildBeechSapling, 2);
            rockLods = new[] { Own(BuildRock(0)), Own(BuildRock(1)) };
            outcropLods = new[] { Own(BuildOutcrop(0)), Own(BuildOutcrop(1)), Own(BuildOutcrop(2)) };
            LoadRockModels();
            snagLods = TreeMeshes(BuildSnag);
            branchedLods = TreeMeshes(BuildBranched);
            LoadPackModels();
            LoadPackTrees();
        }

        T Own<T>(T asset) where T : Object
        {
            owned.Add(asset);
            return asset;
        }

        // sway, flutter: kołysanie na wietrze (shader Osada/Vegetation, Wind.hlsl); 0 = nie rusza się (kamienie).
        // Wszystkie materiały jednej bryły muszą mieć to samo sway, inaczej korona odjedzie od pnia.
        // toned: bryła ma odcienie w UV (MeshBuilder.Tone), więc materiał dostaje paletę koloru.
        // tint: siła odcienia każdego drzewa (VegetationWind.hlsl, OsadaTreeTone); 0 = wszystkie kopie tak samo.
        Material NewMaterial(string name, Color color, float brightness, float sway = 0f, float flutter = 0f,
                             bool toned = false, float tint = 0f)
        {
            var m = Own(new Material(template) { name = name });
            m.SetColor("_BaseColor", color * brightness);
            m.SetFloat("_Sway", sway);
            m.SetFloat("_Flutter", flutter);
            if (toned)
            {
                if (tonePalette == null)
                    tonePalette = Own(BuildTonePalette("TreeTonePalette", new Color(1.08f, 1.03f, 0.85f), new Color(0.9f, 0.98f, 1.12f)));
                m.SetTexture("_BaseMap", tonePalette);
                // UV 0 (bez odcienia) trafia w środek palety, gdzie kolor jest bez zmian.
                m.SetTextureScale("_BaseMap", Vector2.one);
                m.SetTextureOffset("_BaseMap", new Vector2(0.5f, 0.5f));
                m.SetFloat("_TintVariation", tint);
            }
            m.enableInstancing = true;
            return m;
        }

        // [decyzja gracza 2026-12-28] W grupie drzew liściastych widać różnice koloru między drzewami: każda korona ma własny,
        // losowy odcień (_TreeTint), tylko z gamy zieleni, bez żółci i złota. [kolory i siła: propozycja Claude] Liściaste od jasnej,
        // limonkowej po ciemną, szmaragdową zieleń; świerki słabiej, żeby zostały ciemnozielone.
        Material CrownMaterial(string name, Color color, float brightness, float flutter = LeafFlutter, bool conifer = false)
        {
            var m = NewMaterial(name, color, brightness, TreeSway, flutter, true, CrownPatches);
            if (leafPalette == null)
            {
                leafPalette = Own(BuildTonePalette("LeafTonePalette", new Color(0.95f, 1.4f, 0.55f), new Color(0.32f, 0.7f, 0.95f)));
                needlePalette = Own(BuildTonePalette("NeedleTonePalette", new Color(1.05f, 1.35f, 0.8f), new Color(0.6f, 0.9f, 1.35f)));
            }
            m.SetTexture("_BaseMap", conifer ? needlePalette : leafPalette);
            m.SetFloat("_TreeTint", conifer ? 0.7f : 1f);
            return m;
        }

        const float CrownPatches = 0.5f;   // siła łagodnych płatów koloru w lesie (drzewa obok siebie podobne)

        Texture2D tonePalette, leafPalette, needlePalette;

        // [propozycja Claude] Paleta odcieni drzew (decyzja gracza z 2026-12-11: niejednolite kolory), mnożona przez kolor materiału.
        // Poziomo jasność: od 0,7 (u = 0) przez 1 (środek) do 1,3 (u = 1). Pionowo barwa: żółtawa (v = 0),
        // bez zmian (środek), sinawa (v = 1). Środek palety jest dokładnie biały.
        static Texture2D BuildTonePalette(string name, Color yellow, Color blue)
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBAHalf, false, true)
            {
                name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size, v = (y + 0.5f) / size;
                float light = Mathf.Lerp(0.7f, 1.3f, u);
                var hue = v < 0.5f ? Color.LerpUnclamped(yellow, Color.white, v * 2) : Color.LerpUnclamped(Color.white, blue, v * 2 - 1);
                pixels[y * size + x] = new Color(hue.r * light, hue.g * light, hue.b * light, 1);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return texture;
        }

        // [propozycja Claude] Siła kołysania (część wysokości rośliny w lekkim wietrze ok. 1/3 tego, w powiewie ok. 1,7 raza).
        const float TreeSway = 0.018f, LeafFlutter = 0.05f, DeadSway = 0.004f;
        const float BushSway = 0.04f, BushFlutter = 0.025f;
        internal const float ReedSway = 0.09f, SedgeSway = 0.08f, FernSway = 0.05f, StemFlutter = 0.03f;

        // [propozycja Claude] Siła odcienia każdego krzaka (OsadaTreeTone w VegetationWind.hlsl); 0 = wyłączony.
        // 1,6 ustawione na oko po zrzutach z gry: przy 1 różnice były prawie niewidoczne.
        const float CrownTint = 1.6f;

        // [decyzja gracza 2026-12-15] Drzewo na zboczu nie wisi w powietrzu: stoi na najniższym punkcie terenu
        // pod swoimi korzeniami (środek i 8 punktów na okręgu o promieniu reach), więc szeroko rozłożone korzenie
        // modeli po stronie spadku dotykają ziemi, a po stronie wzniesienia chowają się w zboczu.
        static float FootHeight(System.Func<float, float, float> heightAt, float x, float z, float reach)
        {
            float h = heightAt(x, z);
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                h = Mathf.Min(h, heightAt(x + Mathf.Cos(a) * reach, z + Mathf.Sin(a) * reach));
            }
            return h;
        }

        // [propozycja Claude] Jak daleko od osi pnia sięgają korzenie (m): ok. 1/5 szerokości drzewa
        // (samotny dąb ok. 2,6 m, drzewo w lesie ok. 1–1,5 m). Leżące kłody układają się same.
        static float RootReach(TreeData tree)
        {
            float width = tree.Kind switch
            {
                TreeKind.Solitary => 12f,
                TreeKind.Riparian => 7f,
                TreeKind.Maple => 8f,
                TreeKind.Beech => 7.5f,
                TreeKind.Deciduous => 7f,
                TreeKind.Ash => 6.5f,
                TreeKind.DeadBranched => 6f,
                _ => 5f
            };
            return width * 0.2f * Mathf.Sqrt(Mathf.Max(tree.Size, 0.3f));
        }

        // Skala drzewa z niższą wysokością (przysadziste drzewo w górach), szerokość bez zmian.
        static Vector3 Squat(Vector3 scale, float squat) => new Vector3(scale.x, scale.y * squat, scale.z);

        // Dodaje drzewa. brightness < 1 przyciemnia je (okolica za granicą mapy).
        // surfaceAt: lustro wody stojącej albo grunt (dla kłód leżących w wodzie); null = grunt.
        public void AddTrees(List<TreeData> trees, System.Func<float, float, float> heightAt, int seed, float brightness,
                             System.Func<float, float, float> surfaceAt = null, System.Func<float, float, float> snowAt = null)
        {
            // (decyzja gracza 2026-12-11) Uschnięte drzewa w 3 wersjach, drewno w różnych odcieniach, na kłodach i pniakach mech.
            var deadWood = NewMaterial("DeadWood", DeadWoodColor, brightness, DeadSway, 0, true, 0.8f);
            var wetWood = NewMaterial("WetWood", WetWoodColor, brightness, DeadSway, 0, true);
            var moss = NewMaterial("Moss", MossColor, brightness, DeadSway, 0, true, 0.6f);
            var deadMaterials = new[] { deadWood, wetWood, moss };
            var snags = new Species(snagLods, deadMaterials, TreeLods);
            var branched = new Species(branchedLods, deadMaterials, TreeLods);
            var logWood = new[] { BrownWood(brightness), wetWood, moss };
            var logs = new Species(logLods, deadMaterials, LogLods);
            var packLogs = packLogLods != null ? new Species(packLogLods, logWood, LogLods) : null;
            // [decyzja gracza 2026-12-28] Kłody z kodu (szare drewno) i z paczki (brązowe) razem, po równo, z położenia.
            Species snowLogs = null;
            void AddLog(int variant, Vector3 at, Quaternion turn, float length, float thick)
            {
                if (snowLogs != null && snowAt != null && Hash01(at.x, at.z, 72) < snowAt(at.x, at.z) * SnowModelShare)
                {
                    snowLogs.Add(variant, at, Matrix4x4.TRS(at, turn, new Vector3(length, thick, thick)), thick);
                    return;
                }
                bool pack = packLogs != null && PackLogAt(at.x, at.z);
                (pack ? packLogs : logs).Add(pack ? variant : variant / 2, at, Matrix4x4.TRS(at, turn, new Vector3(length, thick, thick)), thick);
            }
            var stumps = new Species(stumpLods, stumpModels ? logWood : deadMaterials, LogLods);
            var trunk = NewMaterial("Trunk", TrunkColor, brightness, TreeSway, toned: true);
            var conifers = new Species(coniferLods, new[] { trunk, CrownMaterial("Conifer", ConiferColor, brightness, conifer: true) }, TreeLods);
            // [decyzja gracza] Drzewa na śniegu (wysoko w górach) są lekko przyprószone: korona wyraźnie jaśniejsza, biaława.
            var snowyConifers = new Species(coniferLods, new[] { trunk, CrownMaterial("SnowyConifer", Color.Lerp(ConiferColor, SnowDust, 0.42f), brightness, conifer: true) }, TreeLods);
            var snowyDeciduous = new Species(deciduousLods, new[] { trunk, CrownMaterial("SnowyDeciduous", Color.Lerp(DeciduousColor, SnowDust, 0.42f), brightness) }, TreeLods);
            var deciduous = new Species(deciduousLods, new[] { trunk, CrownMaterial("Deciduous", DeciduousColor, brightness) }, TreeLods);
            var willows = new Species(willowLods, new[] { trunk, CrownMaterial("Willow", WillowColor, brightness) }, TreeLods);
            var alders = new Species(alderLods, new[] { trunk, CrownMaterial("Alder", AlderColor, brightness) }, TreeLods);
            var solitary = new Species(solitaryLods, new[] { trunk, CrownMaterial("Solitary", SolitaryColor, brightness) }, TreeLods);
            var birches = new Species(birchLods, new[]
            {
                NewMaterial("BirchBark", BirchBarkColor, brightness, TreeSway, toned: true), CrownMaterial("BirchLeaf", BirchLeafColor, brightness),
                NewMaterial("BirchMark", BirchMarkColor, brightness, TreeSway, toned: true)
            }, TreeLods);
            // [decyzja gracza 2026-12-13] Buk (jasnoszary pień), jesion i klon.
            var beeches = new Species(beechLods, new[] { NewMaterial("BeechBark", BeechBarkColor, brightness, TreeSway, toned: true), CrownMaterial("BeechLeaf", BeechLeafColor, brightness) }, TreeLods);
            var ashes = new Species(ashLods, new[] { NewMaterial("AshBark", AshBarkColor, brightness, TreeSway, toned: true), CrownMaterial("AshLeaf", AshLeafColor, brightness, LeafFlutter * 1.4f) }, TreeLods);
            var maples = new Species(mapleLods, new[] { trunk, CrownMaterial("MapleLeaf", MapleLeafColor, brightness) }, TreeLods);

            // [decyzja gracza 2026-12-28] Drzewa z paczek: owocowe i uschnięte. Ze śniegiem tylko kłoda i pniak, w okolicy śniegu
            // [decyzja gracza 2026-12-29: bez drzew ze śniegiem].
            var deadSnowCap = NewMaterial("DeadSnow", SnowColor, brightness, DeadSway, 0, true);
            var packSpecies = new List<Species>();
            Species Pack(Mesh[][] lods, float[] distances, params Material[] materials)
            {
                if (lods == null)
                    return null;
                var species = new Species(lods, materials, distances);
                packSpecies.Add(species);
                return species;
            }
            var birchBark = NewMaterial("PackBirchBark", BirchBarkColor, brightness, TreeSway, toned: true);
            var birchBlack = NewMaterial("PackBirchMark", BirchMarkColor, brightness, TreeSway, toned: true);
            var fruitLeaf = CrownMaterial("FruitLeaf", AppleLeafColor, brightness);
            var apples = Pack(appleLods, TreeLods, trunk, fruitLeaf, NewMaterial("Apple", AppleColor, brightness, TreeSway, LeafFlutter, true));
            var pears = Pack(pearLods, TreeLods, trunk, fruitLeaf, NewMaterial("Pear", PearColor, brightness, TreeSway, LeafFlutter, true));
            var deadBrown = BrownWood(brightness);
            var deadPack = Pack(deadLods, TreeLods, deadBrown);
            var deadBirch = Pack(deadBirchLods, TreeLods, birchBark, null, birchBlack);
            snowLogs = Pack(snowLogLods, LogLods, logWood[0], null, deadSnowCap);
            var snowStumps = Pack(snowStumpLods, LogLods, logWood[0], null, deadSnowCap);

            var random = new System.Random(seed);
            foreach (var tree in trees)
            {
                float snowLevel = snowAt != null ? snowAt(tree.X, tree.Z) : 0f;
                bool snowModel = snowLevel > 0f && Hash01(tree.X, tree.Z, 72) < snowLevel * SnowModelShare;
                int variant = VariantAt(tree.X, tree.Z);
                // Obrót wokół pionu losowy, do tego lekkie pochylenie pnia (z mapy: skraj lasu, wiatr w górach).
                var rotation = Quaternion.Euler(tree.LeanZ, 0, -tree.LeanX) * Quaternion.Euler(0, (float)random.NextDouble() * 360f, 0);
                // Wysoko w górach drzewa niższe i przysadziste (Height < 1); 0 = nie ustalono.
                float squat = tree.Height > 0 ? tree.Height : 1f;
                // Lekko różne proporcje, żeby las nie wyglądał jak z jednej foremki.
                float stretch = 0.9f + (float)random.NextDouble() * 0.2f;
                var position = new Vector3(tree.X, FootHeight(heightAt, tree.X, tree.Z, RootReach(tree)) - 0.3f, tree.Z);
                // Uschnięte drzewa: rozmiary z losu widoku (las i tak się nie zmienia, bo są na końcu listy).
                if (tree.Kind == TreeKind.DeadSnag)
                {
                    // Złamany na różnej wysokości: od ok. 3 do 11 m.
                    float h = (3f + (float)random.NextDouble() * 8f) * tree.Size;
                    snags.Add(variant, position, Matrix4x4.TRS(position, rotation, new Vector3(5f, h, 5f) * Mathf.Sqrt(tree.Size)), h);
                    continue;
                }
                if (tree.Kind == TreeKind.DeadBranched)
                {
                    float h = (8f + (float)random.NextDouble() * 4f) * tree.Size;
                    // Stare z kodu, brzozy i pozostałe z paczek.
                    float which = Hash01(tree.X, tree.Z, 74);
                    var dead = which < 0.2f ? branched : which < 0.4f ? deadBirch : deadPack;
                    (dead ?? branched).Add(variant, position, Matrix4x4.TRS(position, rotation, new Vector3(h * 0.7f, h, h * 0.7f)), h);
                    continue;
                }
                if (tree.Kind == TreeKind.DeadLog)
                {
                    // Kłoda leży płasko: na gruncie albo tuż pod lustrem wody (wystaje z niej górna część).
                    float ground = heightAt(tree.X, tree.Z);
                    float surface = surfaceAt != null ? surfaceAt(tree.X, tree.Z) : ground;
                    var at = new Vector3(tree.X, Mathf.Max(ground + 0.15f, surface - 0.1f), tree.Z);
                    float length = (5f + (float)random.NextDouble() * 5f) * tree.Size;
                    float thick = (0.5f + (float)random.NextDouble() * 0.25f) * Mathf.Sqrt(tree.Size);
                    FitLog(tree.X, tree.Z, ref length, ref thick);
                    var lying = Quaternion.Euler(0, (float)random.NextDouble() * 360f, ((float)random.NextDouble() - 0.5f) * 6f);
                    AddLog(variant, at, lying, length, thick);
                    continue;
                }
                if (tree.Kind == TreeKind.DeadStump)
                {
                    float w = (0.6f + (float)random.NextDouble() * 0.35f) * Mathf.Sqrt(tree.Size);
                    float h = 0.4f + (float)random.NextDouble() * 0.6f;
                    (snowModel && snowStumps != null ? snowStumps : stumps).Add(variant, position, Matrix4x4.TRS(position, rotation, new Vector3(w, h + 0.3f, w)), h);
                    continue;
                }
                if (tree.Kind == TreeKind.FallenLog || tree.Kind == TreeKind.FallenConifer || tree.Kind == TreeKind.FallenDeciduous)
                {
                    // [decyzja gracza] Powalone drzewo leży wzdłuż gruntu: kąt z różnicy wysokości między jego końcami,
                    // więc na zboczu żaden koniec nie wisi w powietrzu.
                    float yaw = (float)random.NextDouble() * 360f;
                    var along = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                    if (tree.Kind == TreeKind.FallenLog)
                    {
                        float length = (6f + (float)random.NextDouble() * 6f) * tree.Size;
                        float thick = (0.45f + (float)random.NextDouble() * 0.2f) * Mathf.Sqrt(tree.Size);
                        FitLog(tree.X, tree.Z, ref length, ref thick);
                        var side = Quaternion.Euler(0, yaw, 0) * Vector3.right;   // kłoda leży wzdłuż swojej osi X
                        float h0 = heightAt(tree.X - side.x * length * 0.5f, tree.Z - side.z * length * 0.5f);
                        float h1 = heightAt(tree.X + side.x * length * 0.5f, tree.Z + side.z * length * 0.5f);
                        float tilt = Mathf.Atan2(h1 - h0, length) * Mathf.Rad2Deg;
                        var at = new Vector3(tree.X, Mathf.Min((h0 + h1) * 0.5f, heightAt(tree.X, tree.Z)) + thick * 0.35f, tree.Z);
                        AddLog(variant, at, Quaternion.Euler(0, yaw, tilt), length, thick);
                    }
                    else
                    {
                        bool conifer = tree.Kind == TreeKind.FallenConifer;
                        float length = (conifer ? 12f : 10f) * tree.Size;
                        float h0 = heightAt(tree.X, tree.Z);
                        float h1 = heightAt(tree.X + along.x * length, tree.Z + along.z * length);
                        float pitch = Mathf.Atan2(h1 - h0, length) * Mathf.Rad2Deg;
                        // Siatka drzewa rośnie wzdłuż osi Y: obrót o ok. 90° kładzie ją wzdłuż „along”.
                        var lying = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(90f - pitch, 0, 0);
                        var at = new Vector3(tree.X, h0 + 0.25f, tree.Z);
                        var scale = conifer ? new Vector3(4.5f * 0.85f, length, 4.5f * 0.6f) : new Vector3(7f * 0.8f, length, 7f * 0.55f);
                        (conifer ? conifers : deciduous).Add(variant, at, Matrix4x4.TRS(at, lying, scale * 1f), 4f);
                    }
                    continue;
                }
                bool snowy = snowLevel >= 1f;
                // [propozycja Claude] Drzewa owocowe: część samotnych drzew na łąkach i pojedyncze, dzikie w lesie.
                if (apples != null && pears != null && (tree.Kind == TreeKind.Solitary && Hash01(tree.X, tree.Z, 75) < FruitAmongSolitary
                                                        || tree.Kind == TreeKind.Deciduous && !snowy && Hash01(tree.X, tree.Z, 75) < FruitInForest))
                {
                    float h = 6.5f * stretch * tree.Size;
                    (Hash01(tree.X, tree.Z, 76) < 0.6f ? apples : pears).Add(variant, position, Matrix4x4.TRS(position, rotation, new Vector3(h, h, h)), h);
                    continue;
                }
                if (snowy && (tree.Kind == TreeKind.Conifer || tree.Kind == TreeKind.Deciduous
                              || tree.Kind == TreeKind.Beech || tree.Kind == TreeKind.Ash || tree.Kind == TreeKind.Maple))
                {
                    if (tree.Kind == TreeKind.Conifer)
                        snowyConifers.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(4.5f, 12f * stretch, 4.5f) * tree.Size, squat)), 12f * tree.Size);
                    else
                        snowyDeciduous.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(7f * stretch, 10f, 7f) * tree.Size, squat)), 10f * tree.Size);
                    continue;
                }
                if (tree.Kind == TreeKind.Conifer)
                    conifers.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(4.5f, 12f * stretch, 4.5f) * tree.Size, squat)), 12f * tree.Size);
                else if (tree.Kind == TreeKind.Alder)
                    alders.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(5f, 12f * stretch, 5f) * tree.Size, squat)), 12f * tree.Size);
                else if (tree.Kind == TreeKind.Birch)
                    birches.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(4.5f, 11f * stretch, 4.5f) * tree.Size, squat)), 11f * tree.Size);
                else if (tree.Kind == TreeKind.Beech)
                    beeches.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(7.5f * stretch, 12f, 7.5f) * tree.Size, squat)), 12f * tree.Size);
                else if (tree.Kind == TreeKind.Ash)
                    ashes.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(6.5f, 13f * stretch, 6.5f) * tree.Size, squat)), 13f * tree.Size);
                else if (tree.Kind == TreeKind.Maple)
                    maples.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(8f * stretch, 9.5f, 8f) * tree.Size, squat)), 9.5f * tree.Size);
                else if (tree.Kind == TreeKind.Solitary)
                    solitary.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(12f * stretch, 11f, 12f) * tree.Size, squat)), 11f * tree.Size);
                else if (tree.Kind == TreeKind.Riparian)
                {
                    // Łęg: wierzby (niskie, szerokie) przemieszane z olchami (smukłe, wyższe).
                    if (random.NextDouble() < 0.55)
                        willows.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(8f * stretch, 8f, 8f) * tree.Size, squat)), 8f * tree.Size);
                    else
                        alders.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(5f, 11f * stretch, 5f) * tree.Size, squat)), 11f * tree.Size);
                }
                else
                    deciduous.Add(variant, position, Matrix4x4.TRS(position, rotation, Squat(new Vector3(7f * stretch, 10f, 7f) * tree.Size, squat)), 10f * tree.Size);
            }
            foreach (var species in packSpecies)
                Finish(species);
            Finish(snags);
            Finish(branched);
            Finish(logs);
            if (packLogs != null)
                Finish(packLogs);
            Finish(stumps);
            Finish(snowyConifers);
            Finish(snowyDeciduous);
            Finish(conifers);
            Finish(deciduous);
            Finish(willows);
            Finish(alders);
            Finish(solitary);
            Finish(birches);
            Finish(beeches);
            Finish(ashes);
            Finish(maples);
        }

        // [propozycja Claude] Krzaki: gęsto na skraju lasu, rzadziej w podszyciu i w kępach na łąkach,
        // pojedynczo w dolnych partiach gór. Nie rosną w wodzie, na stromych zboczach ani na szczytach.
        public void AddBushes(MapData map)
        {
            // [decyzja gracza 2026-12-11] Więcej rodzajów krzaków, każdy w 3 wersjach kształtu i z odcieniem każdego krzaka.
            var wood = NewMaterial("BushWood", TrunkColor, 1f, BushSway, 0, toned: true);
            Species Kind(Mesh[][] lods, string name, Color leaf, Color flower = default) => new Species(lods, new[]
            {
                wood, NewMaterial(name, leaf, 1f, BushSway, BushFlutter, true, CrownTint),
                flower == default ? null : NewMaterial(name + "Flower", flower, 1f, BushSway, BushFlutter, true, 0.6f)
            }, BushLods);
            var leafy = Kind(leafyBushLods, "Bush", BushColor);
            var hawthorn = Kind(hawthornLods, "Hawthorn", HawthornColor, HawthornFlower);
            var rose = Kind(roseLods, "Rose", RoseColor, RoseFlower);
            var juniper = Kind(juniperLods, "Juniper", JuniperColor);
            var dwarfPine = Kind(dwarfPineLods, "DwarfPine", DwarfPineColor);
            var heath = Kind(heathLods, "HeathShrub", HeathShrubColor);
            var spruceSapling = Kind(spruceSaplingLods, "SpruceSapling", ConiferColor);
            var beechSapling = Kind(beechSaplingLods, "BeechSapling", SaplingLeafColor);
            // [decyzja gracza 2026-12-28] Krzaki z paczek: z czerwonymi jagodami i ze śniegiem (tylko w okolicy śniegu).
            var berry = berryBushLods != null ? Kind(berryBushLods, "BerryBush", BushColor, BerryColor) : null;
            var snowBush = snowBushLods != null ? Kind(snowBushLods, "SnowBush", BushColor, SnowColor) : null;
            var random = new System.Random(map.Seed + 99);
            const float block = 3f;
            int n = MapData.Resolution;
            for (float bz = 0; bz < MapData.SizeMeters; bz += block)
            for (float bx = 0; bx < MapData.SizeMeters; bx += block)
            {
                float x = bx + (float)random.NextDouble() * block, z = bz + (float)random.NextDouble() * block;
                float chance = (float)random.NextDouble();
                float size = 0.7f + (float)random.NextDouble() * 0.8f, angle = (float)random.NextDouble() * 360f;
                int cx = Mathf.Min((int)x, n - 1), cz = Mathf.Min((int)z, n - 1);
                int i = MapData.Index(cx, cz);
                var t = map.Types[i];
                if (t == TerrainType.Peak || t == TerrainType.DeepWater || t == TerrainType.ShallowWater
                    || map.StillWater[i] > 0)
                    continue;
                float slope = Slope(map, cx, cz);
                if (slope > 0.8f)
                    continue;
                float probability;
                var zone = BushZone.Meadow;
                // [decyzja gracza] Krzewinki na hali (kępami) i krzaki na rumowisku w przełomach.
                if (map.Ground[i] == GroundKind.AlpineMeadow && t != TerrainType.Peak)
                {
                    float heathPatch = Noise.Fbm(x / 35f, z / 35f, 79, 3);
                    probability = heathPatch > 0.58f ? 0.3f : 0.012f;
                    zone = BushZone.Alpine;
                }
                else if (map.Ground[i] == GroundKind.Scree && map.GorgeAt(x, z) > 0.05f)
                {
                    probability = 0.14f;
                    zone = BushZone.Scree;
                }
                else if (t == TerrainType.Mountain)
                {
                    probability = map.Heights[i] < 70f || snowBush != null && MapView.SnowLevel(map, x, z) > 0.3f ? 0.03f : 0f;
                    zone = BushZone.Mountain;
                }
                else if (map.Forest[i] == 1)
                {
                    probability = 0.4f;                  // skraj lasu
                    zone = BushZone.Edge;
                }
                else if (map.Forest[i] == 2)
                {
                    probability = 0.1f;                  // podszycie
                    zone = BushZone.Undergrowth;
                }
                else
                {
                    // Kępy krzaków na łąkach i przy skraju lasu.
                    float patch = Noise.Fbm(x / 60f, z / 60f, 77, 3);
                    probability = patch > 0.62f ? 0.22f : 0.008f;
                }
                if (chance > probability)
                    continue;
                // Rodzaj i wielkość z położenia krzaka (Hash01), więc los widoku i miejsca krzaków się nie zmieniają.
                // Jałowce częściej wyżej i na zboczach, liściaste krzaki w dolinach.
                bool dark = Noise.Fbm(x / 150f, z / 150f, 78, 2) + map.Heights[i] / 120f > 0.85f;
                float roll = Hash01(x, z, 11), grow = Hash01(x, z, 12);
                // [propozycja Claude] Co kilkanasty krzak (poza halą i podrostem) jest duży, stary.
                float big = grow < 0.07f ? 1.6f : 1f;
                Species kind;
                Vector3 scale;
                float snowLevel = snowBush != null && (zone == BushZone.Alpine || zone == BushZone.Mountain) ? MapView.SnowLevel(map, x, z) : 0f;
                if (snowLevel > 0f && (snowLevel >= 1f || Hash01(x, z, 14) < snowLevel))
                {
                    kind = snowBush;
                    scale = new Vector3(1.8f, 1.3f, 1.8f) * size;
                }
                else if (berry != null && (zone == BushZone.Edge || zone == BushZone.Meadow || zone == BushZone.Undergrowth) && Hash01(x, z, 13) < 0.15f)
                {
                    kind = berry;
                    scale = new Vector3(2f, 1.45f, 2f) * size;
                }
                else if (zone == BushZone.Alpine)
                {
                    // Kosodrzewina płatami, między nimi krzewinki.
                    bool pine = Noise.Fbm(x / 20f, z / 20f, 80, 2) > 0.52f;
                    kind = pine ? dwarfPine : heath;
                    scale = pine ? new Vector3(2.4f, 1.6f, 2.4f) * size : new Vector3(1.6f, 1.3f, 1.6f) * size;
                }
                else if (zone == BushZone.Undergrowth && roll < 0.55f)
                {
                    // Podrost: młode drzewka 2–4 m, świerczki tam, gdzie las jest iglasty (wyżej), buczki niżej.
                    bool spruce = dark || Noise.Fbm(x / 90f, z / 90f, 81, 2) > 0.55f;
                    float h = 2.2f + grow * 2f;
                    kind = spruce ? spruceSapling : beechSapling;
                    scale = spruce ? new Vector3(h * 0.42f, h, h * 0.42f) : new Vector3(h * 0.55f, h, h * 0.55f);
                }
                else if (zone == BushZone.Mountain || dark)
                {
                    kind = juniper;
                    scale = new Vector3(1.4f, 2.1f, 1.4f) * size * big;
                }
                else if (zone == BushZone.Edge || zone == BushZone.Meadow)
                {
                    // Na skraju lasu i w kępach na łąkach także kwitnące, ciernite krzaki.
                    float flowering = zone == BushZone.Meadow ? 0.4f : 0.2f;
                    if (roll < flowering * 0.6f)
                    {
                        kind = hawthorn;
                        scale = new Vector3(2.7f, 1.7f, 2.7f) * size * big;
                    }
                    else if (roll < flowering)
                    {
                        kind = rose;
                        scale = new Vector3(2.2f, 1.3f, 2.2f) * size * big;
                    }
                    else
                    {
                        kind = leafy;
                        scale = new Vector3(2.2f, 1.6f, 2.2f) * size * big * (zone == BushZone.Edge ? 1.1f : 1f);
                    }
                }
                else
                {
                    kind = leafy;
                    scale = new Vector3(2.2f, 1.6f, 2.2f) * size * (zone == BushZone.Undergrowth ? 0.8f : big);
                }
                var m = OnGround(map, x, z, Quaternion.Euler(0, angle, 0), scale, out var position);
                kind.Add(VariantAt(x, z), position, m, Mathf.Max(scale.x, scale.y));
            }
            foreach (var kind in new[] { leafy, hawthorn, rose, juniper, dwarfPine, heath, spruceSapling, beechSapling, berry, snowBush })
                if (kind != null)
                    Finish(kind);
        }

        enum BushZone { Meadow, Edge, Undergrowth, Alpine, Scree, Mountain }

        // [decyzja gracza 2026-12-13] Krzak dopasowany do terenu: na zboczu nie wisi w powietrzu.
        // Spód krzaka idzie za pochyłością (pochylenie bez przechylania: krzak dalej rośnie pionowo,
        // tylko jego podstawa jest niżej po stronie spadku), a tam, gdzie teren pod koroną jest
        // pofalowany, krzak jest wkopany o tyle, żeby żaden brzeg nie odstawał od ziemi.
        static Matrix4x4 OnGround(MapData map, float x, float z, Quaternion rotation, Vector3 scale, out Vector3 position)
        {
            float h = map.HeightAt(x, z);
            // Zasięg spodu korony (bryły krzaków sięgają ok. 0,5 szerokości od środka).
            float r = Mathf.Max(scale.x, scale.z) * 0.5f;
            float gx = (map.HeightAt(x + r, z) - map.HeightAt(x - r, z)) / (2f * r);
            float gz = (map.HeightAt(x, z + r) - map.HeightAt(x, z - r)) / (2f * r);
            // Jak daleko teren pod brzegiem korony schodzi poniżej płaszczyzny pochyłości.
            float gap = 0f;
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f, dx = Mathf.Cos(a) * r, dz = Mathf.Sin(a) * r;
                gap = Mathf.Max(gap, h + gx * dx + gz * dz - map.HeightAt(x + dx, z + dz));
            }
            position = new Vector3(x, h - 0.15f - gap, z);
            var shear = Matrix4x4.identity;
            shear.m10 = gx;
            shear.m12 = gz;
            shear.m13 = -(gx * x + gz * z);
            return shear * Matrix4x4.TRS(position, rotation, scale);
        }

        // Liczba 0..1 z położenia (i soli), bez ruszania losu widoku.
        static float Hash01(float x, float z, uint salt)
        {
            uint h = unchecked((uint)Mathf.RoundToInt(x * 10) * 73856093u ^ (uint)Mathf.RoundToInt(z * 10) * 19349663u ^ salt * 83492791u);
            h ^= h >> 13;
            h = unchecked(h * 0x5bd1e995u);
            h ^= h >> 15;
            return (h & 0xFFFFFF) / (float)0x1000000;
        }

        // Kamienie, głazy i skałki z symulacji (Rocks.cs). Częściowo wkopane w ziemię,
        // żeby na zboczu nie wisiały w powietrzu.
        public void AddRocks(MapData map)
        {
            var stones = RockSpecies(stoneModels, rockLods, "Stone", StoneColor, MossColor, StoneLods);
            var boulders = RockSpecies(forestModels, rockLods, "Boulder", forestModels != null ? ForestRockColor : MossyColor, MossColor, BoulderLods);
            var outcrops = RockSpecies(OutcropModels(map.Recipe.Bedrock), outcropLods, "Outcrop", OutcropColorOf(map.Recipe.Bedrock), MossColor, OutcropLods);
            var erratics = RockSpecies(erraticModels, rockLods, "Erratic", ErraticColor, LichenColor, ErraticLods);
            // [decyzja gracza 2026-12-28] Kamienie ze śniegiem tylko w okolicy śniegu.
            var snowRocks = snowRockModels == null ? null
                : RockSpecies(snowRockModels, rockLods, "SnowRock", OutcropColorOf(map.Recipe.Bedrock), SnowColor, ErraticLods);
            var random = new System.Random(map.Seed + 123);
            foreach (var rock in map.Rocks)
            {
                float R(float a, float b) => a + (float)random.NextDouble() * (b - a);
                float s = rock.Size;
                Vector3 scale;
                Quaternion rotation;
                if (rock.Kind == RockKind.Outcrop)
                {
                    scale = new Vector3(s * R(0.7f, 1f), s * R(0.8f, 1.4f), s * R(0.6f, 0.9f));
                    rotation = Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f));
                }
                else
                {
                    scale = new Vector3(s, s * R(0.55f, 0.85f), s * R(0.75f, 1.1f));
                    rotation = Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
                }
                // Skałki wkopane głębiej (wyrastają ze zbocza), kamienie płycej, żeby nie ginęły w trawie.
                float sink = rock.Kind == RockKind.Outcrop ? 0.25f : rock.Kind == RockKind.Erratic ? 0.18f : 0.12f;
                // Na najniższym punkcie gruntu pod kamieniem: na zboczu nie wisi w powietrzu (decyzja gracza).
                // Modele z Meshy mają szeroką podstawę, więc sprawdzany jest cały jej obwód.
                float floor = FootHeight(map.HeightAt, rock.X, rock.Z, Mathf.Max(scale.x, scale.z) * 0.5f);
                var position = new Vector3(rock.X, floor - scale.y * sink, rock.Z);
                var m = Matrix4x4.TRS(position, rotation, scale);
                var layer = rock.Kind == RockKind.Outcrop ? outcrops : rock.Kind == RockKind.Boulder ? boulders
                    : rock.Kind == RockKind.Erratic ? erratics : stones;
                if (snowRocks != null)
                {
                    float snow = MapView.SnowLevel(map, rock.X, rock.Z);
                    if (snow > 0f && Hash01(rock.X, rock.Z, 72) < snow * 0.9f)
                        layer = snowRocks;
                }
                layer.Add(VariantAt(rock.X, rock.Z), position, m, Mathf.Max(scale.x, scale.y));
            }
            Finish(stones);
            Finish(boulders);
            Finish(outcrops);
            Finish(erratics);
            if (snowRocks != null)
                Finish(snowRocks);
        }

        static float Slope(MapData map, int x, int z)
        {
            int n = MapData.Resolution;
            float H(int px, int pz) => map.Heights[MapData.Index(Mathf.Clamp(px, 0, n - 1), Mathf.Clamp(pz, 0, n - 1))];
            float dx = (H(x + 1, z) - H(x - 1, z)) / 2f, dz = (H(x, z + 1) - H(x, z - 1)) / 2f;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        void Finish(Layer layer)
        {
            layer.Finish(squares);
            if (layer.Count > 0)
                layers.Add(layer);
        }

        void Finish(Species species)
        {
            foreach (var layer in species.Variants)
                Finish(layer);
        }

        // [decyzja gracza 2026-12-28] Modele, które mają się trafiać rzadziej niż inne wersje gatunku: ile razy rzadziej.
        static readonly Dictionary<string, int> RareModels = new Dictionary<string, int>
        {
            { "lisciaste_07_stary", 4 },   // [propozycja Claude: 4] stary dąb z uciętym pniem, zbyt charakterystyczny na częste powtórki
            { "brzoza_09_zwisajaca", 4 },  // [propozycja Claude: 4] zwisająca brzoza, ma mało liści i z daleka wygląda na łysą
        };

        // Gatunek drzewa: osobna warstwa na każdą wersję kształtu, wspólne materiały.
        sealed class Species
        {
            public readonly Layer[] Variants;
            readonly int[] rarity;   // co które drzewo z tą wersją ją zatrzymuje; 1 = każde

            public Species(Mesh[][] lods, Material[] materials, float[] lodDistance)
            {
                Variants = new Layer[lods.Length];
                rarity = new int[lods.Length];
                for (int v = 0; v < lods.Length; v++)
                {
                    Variants[v] = new Layer(lods[v], materials, lodDistance);
                    // Bryły z modelu nazywają się jak plik, z poziomem szczegółów na końcu („lisciaste_07_stary_0”).
                    string name = lods[v][0].name;
                    int end = name.LastIndexOf('_');
                    rarity[v] = RareModels.TryGetValue(end > 0 ? name.Substring(0, end) : name, out int every) ? every : 1;
                }
            }

            // Korona z wielu brył wystaje trochę ponad wysokość i szerokość drzewa: zapas, żeby kwadrat lasu
            // nie znikał z kadru za wcześnie.
            // variant: los z położenia (VariantAt), dzielony przez liczbę wersji gatunku.
            public void Add(int variant, Vector3 position, Matrix4x4 m, float height) =>
                Variants[Pick(variant)].Add(position, m, height * 1.3f);

            int Pick(int variant)
            {
                int count = Variants.Length, v = variant % count, rest = variant / count;
                if (count == 1 || rest % rarity[v] == 0)
                    return v;
                // Rzadka wersja oddaje to drzewo jednej z pozostałych, po równo.
                int other = rest / rarity[v] % (count - 1);
                return other < v ? other : other + 1;
            }
        }

        // Wołane co klatkę.
        public void Draw(Camera camera)
        {
            if (camera == null)
                return;
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            float shadowDistance = pipeline != null ? pipeline.shadowDistance : QualitySettings.shadowDistance;
            var eye = camera.transform.position;
            // Każdy kwadrat mapy sprawdzany raz na klatkę, wspólnie dla wszystkich rodzajów i wersji modeli.
            foreach (var square in squares.Values)
                square.Visible = GeometryUtility.TestPlanesAABB(planes, square.Bounds);
            foreach (var layer in layers)
                layer.Draw(planes, eye, shadowDistance);
        }

        // Jeden rodzaj rośliny (bryła w kilku wersjach i jej materiały) rozłożony na kwadraty.
        sealed class Layer
        {
            readonly Mesh[] lods;
            readonly float[] lodDistance;
            readonly RenderParams[,] parts; // [część bryły, 0: bez cienia / 1: z cieniem]
            readonly Dictionary<long, Cell> building = new Dictionary<long, Cell>();
            Cell[] cells;
            readonly Matrix4x4[][] store;      // [wersja * 2 + cień] → kopie zebrane w tej klatce
            readonly int[,] counts;

            public int Count { get; private set; }

            public Layer(Mesh[] lods, Material[] materials, float[] lodDistance)
            {
                this.lods = lods;
                this.lodDistance = lodDistance;
                parts = new RenderParams[materials.Length, 2];
                var everywhere = new Bounds(Vector3.zero, Vector3.one * 100000f); // odrzucamy sami, kwadratami
                for (int k = 0; k < materials.Length; k++)
                for (int s = 0; s < 2; s++)
                {
                    if (materials[k] == null)
                        continue;
                    parts[k, s] = new RenderParams(materials[k])
                    {
                        shadowCastingMode = s == 1 ? ShadowCastingMode.On : ShadowCastingMode.Off,
                        receiveShadows = true,
                        worldBounds = everywhere
                    };
                }
                store = new Matrix4x4[lods.Length * 2][];
                for (int k = 0; k < store.Length; k++)
                    store[k] = new Matrix4x4[1024];
                counts = new int[lods.Length, 2];
            }

            public void Add(Vector3 position, Matrix4x4 m, float height)
            {
                long key = ((long)Mathf.FloorToInt(position.x / CellSize) << 32) ^ (uint)Mathf.FloorToInt(position.z / CellSize);
                if (!building.TryGetValue(key, out var cell))
                {
                    cell = new Cell();
                    building.Add(key, cell);
                }
                cell.List.Add(m);
                var top = position + Vector3.up * height;
                if (cell.List.Count == 1)
                    cell.Bounds = new Bounds(position, Vector3.zero);
                // Zapas na szerokość korony.
                cell.Bounds.Encapsulate(new Bounds(top - Vector3.up * height / 2, new Vector3(height, height, height)));
                Count++;
            }

            public void Finish(Dictionary<long, Square> squares)
            {
                cells = new Cell[building.Count];
                int k = 0;
                foreach (var pair in building)
                {
                    var cell = pair.Value;
                    if (squares.TryGetValue(pair.Key, out cell.Square))
                        cell.Square.Bounds.Encapsulate(cell.Bounds);
                    else
                        squares.Add(pair.Key, cell.Square = new Square { Bounds = cell.Bounds });
                    cell.Items = cell.List.ToArray();
                    cell.List = null;
                    cell.Center = cell.Bounds.center;
                    cell.Radius = cell.Bounds.extents.magnitude;
                    cells[k++] = cell;
                }
                building.Clear();
            }

            public void Draw(Plane[] planes, Vector3 eye, float shadowDistance)
            {
                for (int l = 0; l < lods.Length; l++)
                    counts[l, 0] = counts[l, 1] = 0;

                float reach = lodDistance[lods.Length - 1];
                foreach (var cell in cells)
                {
                    if (!cell.Square.Visible)
                        continue;
                    // Za daleko, żeby cokolwiek narysować: tani test przed kadrem (rodzaj z wieloma wersjami ma dużo kwadratów).
                    float dx = cell.Center.x - eye.x, dy = cell.Center.y - eye.y, dz = cell.Center.z - eye.z, far = reach + cell.Radius;
                    if (dx * dx + dy * dy + dz * dz > far * far)
                        continue;
                    if (!GeometryUtility.TestPlanesAABB(planes, cell.Bounds))
                        continue;
                    float d = Mathf.Sqrt(cell.Bounds.SqrDistance(eye));
                    int lod = 0;
                    while (lod < lods.Length && d > lodDistance[lod])
                        lod++;
                    if (lod == lods.Length)
                        continue; // za daleko: nie rysujemy
                    int s = d < shadowDistance ? 1 : 0;
                    Append(lod * 2 + s, ref counts[lod, s], cell.Items);
                }

                for (int l = 0; l < lods.Length; l++)
                for (int s = 0; s < 2; s++)
                {
                    int count = counts[l, s];
                    if (count == 0)
                        continue;
                    var mesh = lods[l];
                    var data = store[l * 2 + s];
                    for (int k = 0; k < mesh.subMeshCount && k < parts.GetLength(0); k++)
                    {
                        if (parts[k, s].material == null || mesh.GetIndexCount(k) == 0)
                            continue;
                        for (int start = 0; start < count; start += PerBatch)
                            Graphics.RenderMeshInstanced(parts[k, s], mesh, k, data, Mathf.Min(PerBatch, count - start), start);
                    }
                }
            }

            void Append(int slot, ref int count, Matrix4x4[] items)
            {
                var data = store[slot];
                if (count + items.Length > data.Length)
                {
                    System.Array.Resize(ref data, Mathf.NextPowerOfTwo(count + items.Length));
                    store[slot] = data;
                }
                System.Array.Copy(items, 0, data, count, items.Length);
                count += items.Length;
            }
        }

        // Kwadrat mapy wspólny dla wszystkich warstw (Bounds: wszystko, co w nim rośnie).
        sealed class Square
        {
            public Bounds Bounds;
            public bool Visible;
        }

        readonly Dictionary<long, Square> squares = new Dictionary<long, Square>();

        sealed class Cell
        {
            public Square Square;
            public List<Matrix4x4> List = new List<Matrix4x4>();
            public Matrix4x4[] Items;
            public Bounds Bounds;
            public Vector3 Center;   // kula wokół kwadratu: szybkie odrzucenie za dalekich
            public float Radius;
        }

        // --- Bryły (wysokość 1, podstawa w 0) ---------------------------------------------------

        // Kanciaste bryły: każdy trójkąt ma własne wierzchołki, więc ściany są płaskie (low-poly).
        // Część 0 to pień, część 1 to korona (albo cały krzak), część 2 to drobne znaki (np. plamy na korze brzozy).
        sealed class MeshBuilder
        {
            readonly List<Vector3> vertices = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            public const int Parts = 4;   // czwarta część: tylko rośliny z kilkoma kolorami kwiatów
            readonly List<int>[] submeshes = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };

            // Odcień kolejnych wierzchołków, zapisany w UV (paleta: BuildTonePalette). x: jasność, y: barwa; 0 = bez zmian.
            public Vector2 Tone;

            // Przesunięcie kolejnych brył w bok (np. piętro świerka nie idealnie na osi pnia).
            public Vector3 Offset;

            public void Triangle(int submesh, Vector3 a, Vector3 b, Vector3 c) => Triangle(submesh, a, b, c, Tone, Tone, Tone);

            public void Triangle(int submesh, Vector3 a, Vector3 b, Vector3 c, Vector2 ta, Vector2 tb, Vector2 tc)
            {
                var t = submeshes[submesh];
                a += Offset; b += Offset; c += Offset;
                t.Add(vertices.Count); vertices.Add(a); uvs.Add(ta);
                t.Add(vertices.Count); vertices.Add(b); uvs.Add(tb);
                t.Add(vertices.Count); vertices.Add(c); uvs.Add(tc);
            }

            // Stożek (albo ścięty stożek, gdy topRadius > 0) o osi pionowej.
            // shadeGradient: góra jaśniejsza, dół ciemniejszy (różnica Tone.x między dołem a górą).
            public void Cone(int submesh, int sides, float bottom, float top, float radius, float topRadius = 0, float twist = 0,
                             bool cap = true, float shadeGradient = 0)
            {
                Vector2 Shade(Vector3 p) => shadeGradient == 0 || top == bottom
                    ? Tone : Tone + new Vector2(((p.y - bottom) / (top - bottom) - 0.5f) * shadeGradient, 0);
                void Tri(Vector3 a, Vector3 b, Vector3 c) => Triangle(submesh, a, b, c, Shade(a), Shade(b), Shade(c));
                for (int s = 0; s < sides; s++)
                {
                    float a0 = (s / (float)sides + twist) * Mathf.PI * 2, a1 = ((s + 1) / (float)sides + twist) * Mathf.PI * 2;
                    var b0 = new Vector3(Mathf.Cos(a0) * radius, bottom, Mathf.Sin(a0) * radius);
                    var b1 = new Vector3(Mathf.Cos(a1) * radius, bottom, Mathf.Sin(a1) * radius);
                    if (topRadius <= 0)
                    {
                        Tri(new Vector3(0, top, 0), b1, b0);
                    }
                    else
                    {
                        var t0 = new Vector3(Mathf.Cos(a0) * topRadius, top, Mathf.Sin(a0) * topRadius);
                        var t1 = new Vector3(Mathf.Cos(a1) * topRadius, top, Mathf.Sin(a1) * topRadius);
                        Tri(b0, t1, b1);
                        Tri(b0, t0, t1);
                    }
                    if (cap)
                        Tri(new Vector3(0, bottom, 0), b0, b1); // spód
                }
            }

            // Nieregularna, kanciasta kula: dwudziestościan (20 ścian), a gdy subdivide, podzielony raz (80 ścian),
            // z lekko przesuniętymi wierzchołkami. shadeGradient: wierzch jaśniejszy, spód ciemniejszy (Tone.x ± shadeGradient).
            // rotation: obrót bryły wokół środka (ostre bryły korony leżą w różnych kierunkach).
            public void Blob(int submesh, Vector3 center, Vector3 radius, int seed, bool subdivide = true, float roughness = 0.3f,
                             float shadeGradient = 0, Quaternion? rotation = null)
            {
                var rot = rotation ?? Quaternion.identity;
                float p = (1 + Mathf.Sqrt(5)) / 2;
                var v = new List<Vector3>
                {
                    new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                    new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                    new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1)
                };
                int[] f =
                {
                    0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                    3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
                };
                var faces = new List<int>(f);
                if (subdivide)
                {
                    var mid = new Dictionary<long, int>();
                    int Mid(int a, int b)
                    {
                        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                        if (mid.TryGetValue(key, out int m))
                            return m;
                        v.Add((v[a] + v[b]) * 0.5f);
                        mid[key] = v.Count - 1;
                        return v.Count - 1;
                    }
                    faces.Clear();
                    for (int k = 0; k < f.Length; k += 3)
                    {
                        int a = f[k], b = f[k + 1], c = f[k + 2];
                        int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                        faces.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                    }
                }
                var random = new System.Random(seed);
                var pts = new Vector3[v.Count];
                var tones = new Vector2[v.Count];
                for (int k = 0; k < v.Count; k++)
                {
                    float jitter = 1 - roughness / 2 + (float)random.NextDouble() * roughness;
                    var d = v[k].normalized * jitter;
                    pts[k] = center + rot * Vector3.Scale(d, radius);
                    tones[k] = Tone + new Vector2(v[k].normalized.y * shadeGradient, 0);
                }
                for (int k = 0; k < faces.Count; k += 3)
                    Triangle(submesh, pts[faces[k]], pts[faces[k + 2]], pts[faces[k + 1]],
                             tones[faces[k]], tones[faces[k + 2]], tones[faces[k + 1]]);
            }

            // Ścięty stożek o osi od a do b (dowolnie skierowanej): gałąź, kłoda. Bez denek.
            public void Limb(int submesh, int sides, Vector3 a, Vector3 b, float radiusA, float radiusB)
            {
                var axis = (b - a).normalized;
                var side = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var up = Vector3.Cross(side, axis);
                for (int s = 0; s < sides; s++)
                {
                    float a0 = s / (float)sides * Mathf.PI * 2, a1 = (s + 1) / (float)sides * Mathf.PI * 2;
                    var d0 = side * Mathf.Cos(a0) + up * Mathf.Sin(a0);
                    var d1 = side * Mathf.Cos(a1) + up * Mathf.Sin(a1);
                    Vector3 p0 = a + d0 * radiusA, p1 = a + d1 * radiusA, q0 = b + d0 * radiusB, q1 = b + d1 * radiusB;
                    Triangle(submesh, p0, q1, p1);
                    Triangle(submesh, p0, q0, q1);
                }
            }

            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.subMeshCount = submeshes.Length;
                for (int k = 0; k < submeshes.Length; k++)
                    mesh.SetTriangles(submeshes[k], k);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        // [decyzja gracza 2026-12-11] Każdy gatunek drzewa ma kilka wersji kształtu, losowanych dla każdego drzewa.
        const int TreeVariants = 3;

        // [propozycja Claude] Cieniowanie w bryle drzewa (odcień w UV, paleta: BuildTonePalette).
        const float CrownGradient = 0.12f;    // wierzch bryły korony jaśniejszy, spód ciemniejszy
        const float TrunkGradient = 0.15f;    // pień ciemniejszy u dołu
        const float BlobToneSpread = 0.08f;   // różnice jasności między bryłami korony
        const float BlobHueSpread = 0.1f;     // różnice barwy między bryłami (żółtawa / sinawa)
        const float InnerShade = 0.06f;       // bryły w dole korony ciemniejsze, jak w cieniu liści

        // Bryły drzewa: [wersja][poziom szczegółów].
        Mesh[][] TreeMeshes(System.Func<int, int, Mesh> build, int lods = 3)
        {
            var meshes = new Mesh[TreeVariants][];
            for (int v = 0; v < TreeVariants; v++)
            {
                meshes[v] = new Mesh[lods];
                for (int l = 0; l < lods; l++)
                    meshes[v][l] = Own(build(l, v));
            }
            return meshes;
        }

        // Wersja kształtu drzewa z jego położenia, bez ruszania losu widoku (reszta lasu zostaje taka sama).
        // Liczba 0–2519: Species.Add bierze z niej resztę z dzielenia przez liczbę wersji, a 2520 dzieli się
        // przez każdą liczbę od 1 do 10, więc przy 1–10 modelach gatunku każdy wypada równie często.
        static int VariantAt(float x, float z)
        {
            uint h = unchecked((uint)Mathf.RoundToInt(x * 10) * 73856093u ^ (uint)Mathf.RoundToInt(z * 10) * 19349663u);
            h ^= h >> 13;
            h = unchecked(h * 0x5bd1e995u);
            h ^= h >> 15;
            return (int)(h % 2520);
        }

        static float Rnd(System.Random r, float min, float max) => min + (float)r.NextDouble() * (max - min);

        // Odcień bryły korony: trochę losu, a bryły niżej (h < 0) ciemniejsze.
        static Vector2 BlobTone(System.Random r, float h) =>
            new Vector2(Rnd(r, -BlobToneSpread, BlobToneSpread) + Mathf.Clamp(h - 0.2f, -1f, 0.5f) * InnerShade,
                        Rnd(r, -BlobHueSpread, BlobHueSpread));

        // Pień: ścięty stożek ciemniejszy u dołu.
        static void Trunk(MeshBuilder b, int sides, float top, float radius, float topRadius, bool cap)
        {
            b.Tone = Vector2.zero;
            b.Cone(0, sides, 0f, top, radius, topRadius, 0, cap, TrunkGradient);
        }

        // Korona drzewa liściastego z wielu brył (decyzja gracza: dokładniej i różnorodnie).
        //   center, extent: środek i promienie całej korony,
        //   big: duże bryły dookoła środka, small: drobne bryły na obrzeżu, droop: drobne bryły niżej (wierzba),
        //   limbs: konary z pnia (od wysokości limbFrom) do dużych brył, limbRadius: grubość konaru u pnia.
        // Los zużywany jest tak samo na każdym poziomie szczegółów, więc wersja drzewa ma z bliska i z daleka ten sam zarys.
        // Poziom 0: wszystkie bryły i konary; poziom 1: dwie bryły, poziom 2: jedna, obie w obrysie korony z poziomu 0.
        static void Crown(MeshBuilder b, System.Random r, int lod, int seed, Vector3 center, Vector3 extent, int big, int small,
                          float droop = 0, int limbs = 0, float limbFrom = 0.4f, float limbRadius = 0.028f)
        {
            // Wersja: korona trochę przesunięta w bok (asymetria) i w innych proporcjach.
            center += new Vector3(Rnd(r, -0.05f, 0.05f), Rnd(r, -0.04f, 0.04f), Rnd(r, -0.05f, 0.05f));
            extent = Vector3.Scale(extent, new Vector3(Rnd(r, 0.9f, 1.1f), Rnd(r, 0.9f, 1.1f), Rnd(r, 0.9f, 1.1f)));
            var coreTone = new Vector2(-InnerShade * 0.5f, Rnd(r, -BlobHueSpread, BlobHueSpread) * 0.5f);
            var specs = new List<(Vector3 center, Vector3 radius, Vector2 tone, bool big)>();
            for (int k = 0; k < big; k++)
            {
                float a = (k + Rnd(r, -0.3f, 0.3f)) / big * Mathf.PI * 2, dist = Rnd(r, 0.4f, 0.65f), h = Rnd(r, -0.35f, 0.55f);
                float s = Rnd(r, 0.85f, 1.15f);
                var c = center + new Vector3(Mathf.Cos(a) * extent.x * dist, h * extent.y, Mathf.Sin(a) * extent.z * dist);
                specs.Add((c, new Vector3(extent.x * 0.55f * s, extent.y * 0.6f * s, extent.z * 0.55f * s), BlobTone(r, h), true));
            }
            for (int k = 0; k < small; k++)
            {
                float a = Rnd(r, 0, Mathf.PI * 2), dist = Rnd(r, 0.7f, 0.95f), h = Rnd(r, -0.3f, 0.85f) - droop;
                float s = Rnd(r, 0.8f, 1.2f);
                var c = center + new Vector3(Mathf.Cos(a) * extent.x * dist, h * extent.y, Mathf.Sin(a) * extent.z * dist);
                specs.Add((c, new Vector3(extent.x * 0.32f * s, extent.y * 0.36f * s, extent.z * 0.32f * s), BlobTone(r, h), false));
            }
            var limbEnds = new List<(float from, Vector3 to)>();
            for (int k = 0; k < Mathf.Min(limbs, big); k++)
                limbEnds.Add((limbFrom + Rnd(r, -0.05f, 0.08f), Vector3.Lerp(new Vector3(0, specs[k].center.y, 0), specs[k].center, 0.8f)));

            // Obrys całej korony z bliska (środek i wszystkie bryły): z daleka korona ma ten sam rozmiar i środek,
            // inaczej przy przejściu na prostszą bryłę korona by skakała.
            Vector3 low = center - extent * 0.8f, high = center + extent * 0.8f;
            foreach (var spec in specs)
            {
                low = Vector3.Min(low, spec.center - spec.radius);
                high = Vector3.Max(high, spec.center + spec.radius);
            }
            Vector3 outlineCenter = (low + high) * 0.5f, outline = (high - low) * 0.5f;

            if (lod > 0)
            {
                CrownFar(b, lod, seed, outlineCenter, outline, coreTone);
                return;
            }
            b.Tone = coreTone;
            b.Blob(1, center, extent * 0.8f, seed, false, 0.3f, CrownGradient);
            for (int k = 0; k < specs.Count; k++)
            {
                b.Tone = specs[k].tone;
                b.Blob(1, specs[k].center, specs[k].radius, seed + 1 + k, specs[k].big, 0.3f, CrownGradient);
            }
            {
                b.Tone = new Vector2(-0.03f, 0);
                foreach (var (from, to) in limbEnds)
                    b.Limb(0, 4, new Vector3(0, from, 0), to, limbRadius, limbRadius * 0.4f);
            }
        }

        // Korona z daleka: poziom 1 to główna bryła i jaśniejsza czapa na wierzchu (wierzch korony w słońcu),
        // poziom 2 jedna bryła. Obie w obrysie korony z bliska (outlineCenter, outline), żeby korona nie skakała.
        // sharp: [styl „ostre bryły”] bryły obrócone wokół pionu i bardziej nierówne, jak masy korony z bliska.
        static void CrownFar(MeshBuilder b, int lod, int seed, Vector3 outlineCenter, Vector3 outline, Vector2 coreTone, bool sharp = false)
        {
            float rough = sharp ? 0.35f : 0.3f;
            Quaternion? turn = sharp ? Quaternion.Euler(0, seed * 37 % 360, 0) : (Quaternion?)null;
            if (lod == 2)
            {
                b.Tone = coreTone * 0.5f;
                b.Blob(1, outlineCenter, Vector3.Scale(outline, new Vector3(1.08f, 0.95f, 1.08f)), seed, false, rough, CrownGradient, turn);
                return;
            }
            b.Tone = coreTone;
            b.Blob(1, outlineCenter - new Vector3(0, outline.y * 0.1f, 0), Vector3.Scale(outline, new Vector3(1.08f, 0.85f, 1.08f)),
                   seed, false, rough, CrownGradient, turn);
            b.Tone = new Vector2(InnerShade * 0.5f, coreTone.y);
            b.Blob(1, outlineCenter + new Vector3(0, outline.y * 0.4f, 0), Vector3.Scale(outline, new Vector3(0.6f, 0.55f, 0.6f)),
                   seed + 1, false, rough, CrownGradient, turn);
        }

        // [decyzja gracza 2026-12-13: styl wersji 3, kształty jak w Diplomacy is Not an Option] Korona z kilku dużych,
        // kanciastych mas zamiast wielu drobnych brył: sylwetkę widać z wysoka, kanty są wyraźne.
        // [decyzja gracza 2026-12-13: „ostre bryły” z podglądu wersji drzew] Masy to niepodzielone dwudziestościany
        // (20 dużych ścian) z mocno nierówną powierzchnią, każdy losowo obrócony: korona wygląda jak z ostrych brył.
        // [propozycja Claude] Masy wyraźnie spłaszczone (y < 0,8·x) obracają się tylko wokół pionu, żeby nie stawały dęba.
        // Sąsiednie masy różnią się jasnością (MassToneStep), masy wyżej są jaśniejsze (MassTopLight), każda ma jaśniejszy wierzch.
        //   masses: środek i promienie kolejnych mas (przed losowym przesunięciem wersji),
        //   limbs: konary z pnia (od wysokości limbFrom) do pierwszych mas bocznych (masy od indeksu 1).
        const float MassToneStep = 0.10f;
        const float MassTopLight = 0.14f;
        const float MassRoughness = 0.4f;

        static void MassCrown(MeshBuilder b, System.Random r, int lod, int seed, List<(Vector3 center, Vector3 radius)> masses,
                              int limbs = 0, float limbFrom = 0.4f, float limbRadius = 0.03f)
        {
            // Wersja: cała korona trochę przesunięta w bok, każda masa trochę inna.
            var shift = new Vector3(Rnd(r, -0.03f, 0.03f), 0, Rnd(r, -0.03f, 0.03f));
            float lowY = float.MaxValue, highY = float.MinValue;
            foreach (var m in masses)
            {
                lowY = Mathf.Min(lowY, m.center.y);
                highY = Mathf.Max(highY, m.center.y);
            }
            var specs = new List<(Vector3 center, Vector3 radius, Vector2 tone, Quaternion rot)>();
            for (int k = 0; k < masses.Count; k++)
            {
                var c = masses[k].center + shift + new Vector3(Rnd(r, -0.02f, 0.02f), Rnd(r, -0.02f, 0.02f), Rnd(r, -0.02f, 0.02f));
                var rad = masses[k].radius * Rnd(r, 0.92f, 1.08f);
                float up = highY > lowY ? (masses[k].center.y - lowY) / (highY - lowY) - 0.5f : 0f;
                var tone = new Vector2((k % 2 == 0 ? 0.5f : -0.5f) * MassToneStep + up * MassTopLight + Rnd(r, -0.03f, 0.03f),
                                       Rnd(r, -BlobHueSpread, BlobHueSpread));
                bool flat = rad.y < rad.x * 0.8f;
                var rot = flat ? Quaternion.Euler(0, Rnd(r, 0, 360), 0)
                               : Quaternion.Euler(Rnd(r, 0, 360), Rnd(r, 0, 360), Rnd(r, 0, 360));
                specs.Add((c, rad, tone, rot));
            }
            Vector3 low = specs[0].center, high = specs[0].center;
            foreach (var s in specs)
            {
                low = Vector3.Min(low, s.center - s.radius);
                high = Vector3.Max(high, s.center + s.radius);
            }
            if (lod > 0)
            {
                CrownFar(b, lod, seed, (low + high) * 0.5f, (high - low) * 0.5f, new Vector2(-InnerShade * 0.5f, specs[0].tone.y * 0.5f), true);
                return;
            }
            for (int k = 0; k < specs.Count; k++)
            {
                b.Tone = specs[k].tone;
                b.Blob(1, specs[k].center, specs[k].radius, seed + k, false, MassRoughness, CrownGradient, specs[k].rot);
            }
            b.Tone = new Vector2(-0.03f, 0);
            for (int k = 1; k <= Mathf.Min(limbs, specs.Count - 1); k++)
            {
                var to = Vector3.Lerp(new Vector3(0, specs[k].center.y, 0), specs[k].center, 0.7f);
                b.Limb(0, 4, new Vector3(0, limbFrom + Rnd(r, -0.04f, 0.04f), 0), to, limbRadius, limbRadius * 0.45f);
            }
        }

        // Masy rozstawione w pierścieniu: count mas w odległości dist od osi, na wysokości y, o promieniach radius.
        static void Ring(List<(Vector3, Vector3)> masses, System.Random r, int count, float dist, float y, Vector3 radius)
        {
            float start = Rnd(r, 0f, Mathf.PI * 2);
            for (int k = 0; k < count; k++)
            {
                float a = start + (k + Rnd(r, -0.15f, 0.15f)) / count * Mathf.PI * 2, d = dist * Rnd(r, 0.9f, 1.1f);
                masses.Add((new Vector3(Mathf.Cos(a) * d, y + Rnd(r, -0.03f, 0.03f), Mathf.Sin(a) * d), radius));
            }
        }

        // Świerk [decyzja gracza 2026-12-13: „ostre bryły”]: pień i trzy (w jednej wersji cztery) pięcioboczne ostrosłupy
        // piętrami, dolny najszerszy, każdy obrócony i trochę przesunięty w bok, niższe ciemniejsze.
        // Dalej: dwa ostrosłupy, a daleko jeden, bez pnia.
        static Mesh BuildConifer(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1000 + variant * 7919);
            float width = Rnd(r, 0.9f, 1.1f), start = Rnd(r, 0.1f, 0.16f);
            if (lod == 0)
            {
                Trunk(b, 5, 0.3f, 0.06f, 0.035f, true);
                int tiers = variant == 1 ? 4 : 3;
                for (int k = 0; k < tiers; k++)
                {
                    float t = k / (float)(tiers - 1);
                    float bottom = Mathf.Lerp(start, 0.62f, t), top = Mathf.Lerp(0.55f, 1.0f, t);
                    float radius = Mathf.Lerp(0.44f, 0.2f, t) * width * Rnd(r, 0.94f, 1.06f);
                    b.Offset = new Vector3(Rnd(r, -0.025f, 0.025f), 0, Rnd(r, -0.025f, 0.025f)) * (1 - t);
                    b.Tone = new Vector2((k % 2 == 0 ? -0.04f : 0.04f) - InnerShade * (1 - t) + Rnd(r, -0.03f, 0.03f), Rnd(r, -0.08f, 0.08f));
                    b.Cone(1, 5, bottom, top, radius, 0, Rnd(r, 0f, 1f), true, CrownGradient);
                }
                b.Offset = Vector3.zero;
            }
            else if (lod == 1)
            {
                Trunk(b, 4, 0.2f, 0.05f, 0.03f, false);
                b.Tone = new Vector2(-InnerShade * 0.6f, Rnd(r, -0.06f, 0.06f));
                b.Cone(1, 5, start, 0.7f, 0.44f * width, 0, 0, false, CrownGradient);
                b.Tone = new Vector2(0.02f, Rnd(r, -0.06f, 0.06f));
                b.Cone(1, 5, 0.45f, 1.0f, 0.3f * width, 0, 0.1f, false, CrownGradient);
            }
            else
            {
                b.Tone = new Vector2(-0.02f, 0);
                b.Cone(1, 5, 0.1f, 1.0f, 0.45f * width, 0, 0, false, CrownGradient);
            }
            return b.Build("Conifer" + variant + "_" + lod);
        }

        // Drzewo liściaste [styl wersji 3]: gruby, krótki pień i okrągła korona z 4–5 mas: duża środkowa,
        // 2–3 boczne trochę niżej i mała na szczycie. Dalej prostsze bryły.
        static Mesh BuildDeciduous(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1100 + variant * 7919);
            if (lod < 2)
                Trunk(b, lod == 0 ? 6 : 4, lod == 0 ? 0.55f : 0.5f, 0.085f, 0.05f, lod == 0);
            var masses = new List<(Vector3, Vector3)> { (new Vector3(0, 0.68f, 0), new Vector3(0.3f, 0.25f, 0.3f)) };
            Ring(masses, r, variant == 1 ? 2 : 3, 0.22f, 0.6f, new Vector3(0.21f, 0.18f, 0.21f));
            masses.Add((new Vector3(Rnd(r, -0.05f, 0.05f), variant == 1 ? 0.88f : 0.85f, Rnd(r, -0.05f, 0.05f)), new Vector3(0.17f, 0.14f, 0.17f)));
            MassCrown(b, r, lod, 11 + variant * 50, masses, 3, 0.42f);
            return b.Build("Deciduous" + variant + "_" + lod);
        }

        // Wierzba [styl wersji 3]: krótki, gruby pień i szeroka korona z czterech spłaszczonych mas,
        // trzy boczne nawisają nisko po bokach.
        static Mesh BuildWillow(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1200 + variant * 7919);
            if (lod < 2)
                Trunk(b, lod == 0 ? 6 : 4, lod == 0 ? 0.4f : 0.35f, 0.1f, 0.06f, lod == 0);
            var masses = new List<(Vector3, Vector3)> { (new Vector3(0, 0.6f, 0), new Vector3(0.34f, 0.2f, 0.34f)) };
            Ring(masses, r, 3, 0.3f, variant == 2 ? 0.38f : 0.42f, new Vector3(0.19f, 0.23f, 0.19f));
            if (variant != 1)
                masses.Add((new Vector3(Rnd(r, -0.04f, 0.04f), 0.74f, Rnd(r, -0.04f, 0.04f)), new Vector3(0.2f, 0.12f, 0.2f)));
            MassCrown(b, r, lod, 31 + variant * 50, masses, 3, 0.3f, 0.04f);
            return b.Build("Willow" + variant + "_" + lod);
        }

        // Samotne drzewo (dąb, lipa na łące) [styl wersji 3]: krótki, gruby pień, który rozwidla się nisko,
        // i szeroka, niska korona z 5–6 mas szeroko rozstawionych.
        static Mesh BuildSolitary(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1300 + variant * 7919);
            if (lod == 0)
            {
                Trunk(b, 6, 0.36f, 0.09f, 0.055f, true);
                b.Cone(0, 5, 0.25f, 0.5f, 0.045f, 0.02f, 0.1f, true, TrunkGradient);
            }
            else if (lod == 1)
                Trunk(b, 4, 0.4f, 0.09f, 0.055f, false);
            var masses = new List<(Vector3, Vector3)> { (new Vector3(0, 0.58f, 0), new Vector3(0.36f, 0.2f, 0.36f)) };
            Ring(masses, r, variant == 1 ? 3 : 4, 0.33f, 0.54f, new Vector3(0.22f, 0.16f, 0.22f));
            masses.Add((new Vector3(Rnd(r, -0.06f, 0.06f), 0.72f, Rnd(r, -0.06f, 0.06f)), new Vector3(0.2f, 0.13f, 0.2f)));
            MassCrown(b, r, lod, 71 + variant * 50, masses, 4, 0.3f, 0.04f);
            return b.Build("Solitary" + variant + "_" + lod);
        }

        // Brzoza: smukły, biały pień z czarnymi plamami prawie do czubka i lekka, wąska korona z małych brył,
        // przez którą widać pień. Dalej bez plam, daleko prosty pień i jedna bryła.
        static Mesh BuildBirch(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1400 + variant * 7919);
            if (lod == 0)
            {
                Trunk(b, 6, 0.85f, 0.035f, 0.012f, true);
                // Plamy: cienkie, ciemne pierścienie trochę grubsze od pnia, nieregularnie rozmieszczone.
                float[] marks = { 0.1f, 0.19f, 0.31f, 0.4f, 0.52f };
                foreach (float m in marks)
                {
                    float rm = 0.035f - m * 0.025f + 0.003f;
                    b.Cone(2, 6, m, m + 0.018f, rm, rm, m * 3f, false);
                }
            }
            else
                Trunk(b, lod == 1 ? 4 : 3, lod == 1 ? 0.7f : 0.5f, 0.035f, lod == 1 ? 0.015f : 0.02f, false);
            // [styl wersji 3] Lekka korona z trzech wąskich mas jedna nad drugą, przesuniętych w bok: między nimi widać pień.
            var masses = new List<(Vector3, Vector3)>();
            float side = Rnd(r, 0f, Mathf.PI * 2);
            for (int k = 0; k < 3; k++)
            {
                float a = side + k * 2.2f, d = k == 2 ? 0.02f : 0.08f;
                masses.Add((new Vector3(Mathf.Cos(a) * d, 0.62f + k * 0.13f, Mathf.Sin(a) * d), new Vector3(0.16f, 0.13f, 0.16f) * (1 - k * 0.15f)));
            }
            MassCrown(b, r, lod, 81 + variant * 50, masses, 2, 0.5f, 0.014f);
            return b.Build("Birch" + variant + "_" + lod);
        }

        // Olcha [styl wersji 3]: prosty pień i wąska, jajowata korona z trzech mas jedna nad drugą.
        static Mesh BuildAlder(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1500 + variant * 7919);
            if (lod < 2)
                Trunk(b, lod == 0 ? 6 : 4, lod == 0 ? 0.5f : 0.45f, 0.075f, 0.04f, lod == 0);
            var masses = new List<(Vector3, Vector3)>
            {
                (new Vector3(0, 0.62f, 0), new Vector3(0.26f, 0.2f, 0.26f)),
                (new Vector3(Rnd(r, -0.05f, 0.05f), 0.78f, Rnd(r, -0.05f, 0.05f)), new Vector3(0.22f, 0.18f, 0.22f)),
                (new Vector3(Rnd(r, -0.03f, 0.03f), 0.91f, Rnd(r, -0.03f, 0.03f)), new Vector3(0.14f, 0.11f, 0.14f)),
            };
            if (variant == 2)
                Ring(masses, r, 1, 0.18f, 0.66f, new Vector3(0.15f, 0.14f, 0.15f));
            MassCrown(b, r, lod, 41 + variant * 50, masses, 2, 0.45f);
            return b.Build("Alder" + variant + "_" + lod);
        }

        // [decyzja gracza 2026-12-13] Buk [styl wersji 3]: gładki, jasnoszary pień (osobny materiał)
        // i gęsta, kopulasta korona: duża masa w środku, 4 boczne dookoła i szeroka czapa na szczycie.
        static Mesh BuildBeech(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1600 + variant * 7919);
            if (lod < 2)
                Trunk(b, lod == 0 ? 6 : 4, lod == 0 ? 0.6f : 0.55f, 0.065f, 0.035f, lod == 0);
            var masses = new List<(Vector3, Vector3)> { (new Vector3(0, 0.66f, 0), new Vector3(0.34f, 0.27f, 0.34f)) };
            Ring(masses, r, variant == 1 ? 3 : 4, 0.24f, 0.6f, new Vector3(0.2f, 0.18f, 0.2f));
            masses.Add((new Vector3(Rnd(r, -0.04f, 0.04f), 0.86f, Rnd(r, -0.04f, 0.04f)), new Vector3(0.24f, 0.15f, 0.24f)));
            MassCrown(b, r, lod, 91 + variant * 50, masses, 3, 0.48f, 0.025f);
            return b.Build("Beech" + variant + "_" + lod);
        }

        // [decyzja gracza 2026-12-13] Jesion [styl wersji 3]: wysoki, prosty pień i lekka, ażurowa korona
        // z małych mas rozstawionych z przerwami (przez koronę widać konary i niebo).
        static Mesh BuildAsh(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1700 + variant * 7919);
            if (lod < 2)
                Trunk(b, lod == 0 ? 6 : 4, lod == 0 ? 0.78f : 0.7f, 0.05f, 0.022f, lod == 0);
            var masses = new List<(Vector3, Vector3)> { (new Vector3(0, 0.8f, 0), new Vector3(0.15f, 0.12f, 0.15f)) };
            Ring(masses, r, variant == 2 ? 4 : 3, 0.25f, 0.64f, new Vector3(0.15f, 0.11f, 0.15f));
            Ring(masses, r, 2, 0.17f, 0.82f, new Vector3(0.13f, 0.1f, 0.13f));
            masses.Add((new Vector3(Rnd(r, -0.04f, 0.04f), 0.94f, Rnd(r, -0.04f, 0.04f)), new Vector3(0.11f, 0.08f, 0.11f)));
            MassCrown(b, r, lod, 101 + variant * 50, masses, 5, 0.5f, 0.02f);
            return b.Build("Ash" + variant + "_" + lod);
        }

        // [decyzja gracza 2026-12-13] Klon [styl wersji 3]: krótszy, gruby pień i szeroka, okrągła,
        // gęsta korona z dużej masy w środku i 4–5 bocznych zwartych dookoła.
        static Mesh BuildMaple(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(1800 + variant * 7919);
            if (lod < 2)
                Trunk(b, lod == 0 ? 6 : 4, lod == 0 ? 0.45f : 0.4f, 0.085f, 0.05f, lod == 0);
            var masses = new List<(Vector3, Vector3)> { (new Vector3(0, 0.6f, 0), new Vector3(0.36f, 0.3f, 0.36f)) };
            Ring(masses, r, variant == 0 ? 5 : 4, 0.27f, 0.55f, new Vector3(0.22f, 0.2f, 0.22f));
            masses.Add((new Vector3(Rnd(r, -0.05f, 0.05f), 0.83f, Rnd(r, -0.05f, 0.05f)), new Vector3(0.22f, 0.15f, 0.22f)));
            MassCrown(b, r, lod, 111 + variant * 50, masses, 3, 0.36f, 0.035f);
            return b.Build("Maple" + variant + "_" + lod);
        }

        // --- Uschnięte drzewa (decyzja gracza). Część 0: wyblakłe drewno, część 1: ciemne, mokre drewno.

        // Poszarpany koniec złamanego pnia na wysokości y: ciemne wnętrze i kilka drzazg sterczących do góry.
        static void BrokenTop(MeshBuilder b, int sides, float y, float radius, int seed, float splinter = 1f)
        {
            var random = new System.Random(seed);
            var rim = new Vector3[sides];
            for (int s = 0; s < sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2;
                rim[s] = new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
            }
            var center = new Vector3(0, y - radius * 0.6f, 0);
            for (int s = 0; s < sides; s++)
            {
                var a = rim[s];
                var c = rim[(s + 1) % sides];
                // Co druga krawędź: drzazga (trójkąt wystający w górę), reszta: ciemny, zapadnięty środek.
                if (s % 2 == 0)
                {
                    float tall = radius * (1.5f + (float)random.NextDouble() * 3f) * splinter;
                    var tip = (a + c) * 0.5f * 0.7f + new Vector3(0, tall, 0);
                    b.Triangle(0, a, tip, c);
                    b.Triangle(1, a, c, tip);
                }
                b.Triangle(1, center, c, a);
            }
        }

        // Krzywy pień z kilku odcinków: punkty osi od ziemi do wierzchołka, z wychyleniem do ±lean w bok.
        static Vector3[] CrookedAxis(System.Random r, int segments, float top, float lean)
        {
            var axis = new Vector3[segments + 1];
            for (int k = 1; k <= segments; k++)
            {
                float t = k / (float)segments;
                axis[k] = new Vector3(Rnd(r, -lean, lean) * t, top * t, Rnd(r, -lean, lean) * t);
            }
            return axis;
        }

        // Punkt na osi pnia na wysokości y.
        static Vector3 AxisAt(Vector3[] axis, float y)
        {
            for (int k = 1; k < axis.Length; k++)
                if (y <= axis[k].y || k == axis.Length - 1)
                    return Vector3.Lerp(axis[k - 1], axis[k], Mathf.InverseLerp(axis[k - 1].y, axis[k].y, y));
            return axis[axis.Length - 1];
        }

        // Pień wzdłuż osi, zwężający się od radius do topRadius; drewno u dołu ciemniejsze (mokre, w cieniu).
        static void CrookedTrunk(MeshBuilder b, int sides, Vector3[] axis, float radius, float topRadius, float startY = 0)
        {
            float top = axis[axis.Length - 1].y;
            for (int k = 1; k < axis.Length; k++)
            {
                float t0 = (k - 1) / (float)(axis.Length - 1), t1 = k / (float)(axis.Length - 1);
                var from = k == 1 ? AxisAt(axis, startY) : axis[k - 1];
                // Odcinki lekko na siebie zachodzą, żeby na zgięciu nie było szpary.
                if (k > 1)
                    from -= (axis[k] - axis[k - 1]).normalized * 0.02f;
                b.Tone = new Vector2(Mathf.Lerp(-0.1f, 0.06f, t0), 0);
                b.Limb(0, sides, from, axis[k], Mathf.Lerp(radius, topRadius, t0), Mathf.Lerp(radius, topRadius, t1));
            }
            b.Tone = Vector2.zero;
        }

        // Huby (grzyby nadrzewne): płaskie, jasne półki przyklejone do boku pnia.
        static void Fungi(MeshBuilder b, System.Random r, Vector3[] axis, float radius, int count, int seed)
        {
            for (int k = 0; k < count; k++)
            {
                float y = Rnd(r, 0.15f, 0.6f) * axis[axis.Length - 1].y, a = Rnd(r, 0, Mathf.PI * 2);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                b.Tone = new Vector2(0.28f, -0.7f);
                b.Blob(0, AxisAt(axis, y) + dir * radius * 1.1f, new Vector3(radius * 0.7f, 0.007f, radius * 0.7f), seed + k, false, 0.2f);
            }
            b.Tone = Vector2.zero;
        }

        // Stojący, nagi pień złamany u góry (wysokość złamania to skala kopii). Przy ziemi mokry, ciemny pas.
        // (decyzja gracza 2026-12-11) 3 wersje: z hubami, z kikutami gałęzi, z długą drzazgą na złamaniu.
        static Mesh BuildSnag(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(3000 + variant * 7919);
            var axis = CrookedAxis(r, lod == 0 ? 3 : 1, 0.94f, 0.02f);
            var top = axis[axis.Length - 1];
            int stubs = variant == 1 ? 3 : 1, fungi = variant == 0 ? 3 : variant == 2 ? 1 : 0;
            if (lod == 2)
            {
                b.Cone(0, 3, 0f, 1f, 0.06f, 0.03f, 0, false);
                return b.Build("Snag" + variant + "_" + lod);
            }
            int sides = lod == 0 ? 7 : 5;
            if (lod == 0)
                b.Cone(1, 7, 0f, 0.08f, 0.066f, 0.058f);
            CrookedTrunk(b, sides, axis, 0.058f, 0.042f, lod == 0 ? 0.06f : 0);
            b.Offset = new Vector3(top.x, 0, top.z);
            b.Tone = new Vector2(0.06f, 0);
            BrokenTop(b, sides, top.y, 0.042f, 91 + variant, variant == 2 ? 2.2f : 1f);
            b.Offset = Vector3.zero;
            b.Tone = Vector2.zero;
            if (lod == 0)
            {
                // Kikuty dawnych gałęzi: krótkie, sterczące w bok i lekko w górę.
                for (int k = 0; k < stubs; k++)
                {
                    float y = Rnd(r, 0.45f, 0.85f), a = Rnd(r, 0, Mathf.PI * 2);
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    var from = AxisAt(axis, y);
                    b.Limb(0, 4, from, from + dir * Rnd(r, 0.04f, 0.08f) + Vector3.up * 0.03f, 0.012f, 0.005f);
                }
                Fungi(b, r, axis, 0.05f, fungi, 3050 + variant * 10);
            }
            return b.Build("Snag" + variant + "_" + lod);
        }

        // Martwe drzewo z gołymi, krzywymi gałęziami i odłamanym wierzchołkiem.
        // 3 wersje: inny układ, długość i wygięcie gałęzi; część gałęzi złamana.
        static Mesh BuildBranched(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(3100 + variant * 7919);
            var axis = CrookedAxis(r, lod == 0 ? 3 : 2, 0.86f, 0.03f);
            // Gałęzie losuje się zawsze tak samo dla wszystkich poziomów, a dalej rysuje tylko najdłuższe:
            // obrys z daleka zostaje ten sam.
            int total = 5 + variant;
            var limbs = new List<(float y, float a, float len, float rise, float bend, bool broken)>();
            float angle = Rnd(r, 0, 360);
            for (int k = 0; k < total; k++)
            {
                angle += 137.5f + Rnd(r, -25, 25);
                float y = Mathf.Lerp(0.38f, 0.8f, k / (float)(total - 1)) + Rnd(r, -0.04f, 0.04f);
                float len = Mathf.Lerp(0.36f, 0.16f, (y - 0.38f) / 0.42f) * Rnd(r, 0.8f, 1.15f);
                bool broken = k % 3 == 2;
                limbs.Add((y, angle * Mathf.Deg2Rad, broken ? len * 0.4f : len, Rnd(r, 0.12f, 0.3f), Rnd(r, -0.08f, 0.1f), broken));
            }
            int count = lod == 0 ? total : lod == 1 ? 3 : 2;
            var drawn = limbs.OrderByDescending(l => l.len).Take(count);
            int sides = lod == 0 ? 6 : lod == 1 ? 4 : 3;
            CrookedTrunk(b, sides, axis, 0.035f, 0.013f);
            var top = axis[axis.Length - 1];
            if (lod == 0)
            {
                b.Cone(1, 6, 0f, 0.05f, 0.04f, 0.035f);
                b.Offset = new Vector3(top.x, 0, top.z);
                BrokenTop(b, 6, top.y, 0.013f, 92 + variant);
                b.Offset = Vector3.zero;
            }
            int limbSides = lod == 0 ? 4 : 3;
            foreach (var l in drawn)
            {
                var dir = new Vector3(Mathf.Cos(l.a), 0, Mathf.Sin(l.a));
                var from = AxisAt(axis, l.y);
                // Gałąź wygięta: w połowie wyżej albo niżej niż prosto.
                var mid = from + dir * l.len * 0.55f + Vector3.up * (l.rise * 0.35f + l.bend * l.len);
                var end = from + dir * l.len + Vector3.up * l.rise;
                b.Tone = new Vector2(Rnd(r, -0.04f, 0.06f), 0);
                b.Limb(0, limbSides, from, mid, 0.014f, 0.009f);
                if (l.broken)
                {
                    b.Limb(0, limbSides, mid, mid + (mid - from) * 0.3f, 0.009f, 0.007f);
                    continue;
                }
                b.Limb(0, limbSides, mid, end, 0.009f, 0.002f);
                if (lod == 0)
                {
                    // Gałązki od połowy i z końca gałęzi, w bok i do góry.
                    var twigDir = Quaternion.Euler(0, Rnd(r, 35, 60) * (r.Next(2) == 0 ? 1 : -1), 0) * dir;
                    b.Limb(0, 3, mid, mid + twigDir * l.len * 0.35f + Vector3.up * l.rise * 0.5f, 0.006f, 0.001f);
                    var tipDir = Quaternion.Euler(0, Rnd(r, -40, 40), 0) * dir;
                    var bend = end - Vector3.up * l.rise * 0.2f;
                    b.Limb(0, 3, Vector3.Lerp(mid, end, 0.7f), bend + tipDir * l.len * 0.2f + Vector3.up * l.rise * 0.3f, 0.004f, 0.001f);
                }
            }
            b.Tone = Vector2.zero;
            if (lod == 0)
                Fungi(b, r, axis, 0.03f, variant == 1 ? 2 : 0, 3150 + variant * 10);
            return b.Build("DeadBranched" + variant + "_" + lod);
        }

        // Przewrócona kłoda: pień leżący wzdłuż osi X (długość i grubość to skala kopii), lekko wygięty, z kikutami
        // gałęzi, mchem na wierzchu i ciemnymi, mokrymi końcami. Część 2: mech.
        // 3 wersje: z wyrwaną bryłą korzeni, z kikutami i mchem, z obydwoma końcami złamanymi.
        static Mesh BuildLog(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(3200 + variant * 7919);
            int sides = lod == 0 ? 8 : 5;
            int segments = lod == 0 ? 3 : 1;
            var axis = new Vector3[segments + 1];
            var radius = new float[segments + 1];
            for (int k = 0; k <= segments; k++)
            {
                float t = k / (float)segments;
                bool end = k == 0 || k == segments;
                axis[k] = new Vector3(t - 0.5f, end ? 0 : Rnd(r, -0.06f, 0.06f), end ? 0 : Rnd(r, -0.12f, 0.12f));
                radius[k] = Mathf.Lerp(0.5f, 0.38f, t);
            }
            for (int k = 1; k <= segments; k++)
            {
                b.Tone = new Vector2(Rnd(r, -0.06f, 0.06f), 0);
                var from = k > 1 ? axis[k - 1] - (axis[k] - axis[k - 1]).normalized * 0.04f : axis[k - 1];
                b.Limb(0, sides, from, axis[k], radius[k - 1], radius[k]);
            }
            b.Tone = Vector2.zero;
            // Końce: ciemne przekroje (w wersji 2 obydwa złamane, z drzazgami).
            var a = axis[0];
            var c = axis[segments];
            for (int s = 0; s < sides; s++)
            {
                float a0 = s / (float)sides * Mathf.PI * 2, a1 = (s + 1) / (float)sides * Mathf.PI * 2;
                var d0 = new Vector3(0, Mathf.Sin(a0), Mathf.Cos(a0));
                var d1 = new Vector3(0, Mathf.Sin(a1), Mathf.Cos(a1));
                b.Triangle(1, c, c + d1 * radius[segments], c + d0 * radius[segments]);
                b.Triangle(1, a, a + d0 * radius[0], a + d1 * radius[0]);
                if (lod == 0 && variant == 2 && s % 2 == 0)
                {
                    var tip = c + (d0 + d1) * 0.5f * radius[segments] * 0.6f + Vector3.right * Rnd(r, 0.03f, 0.08f);
                    b.Triangle(0, c + d0 * radius[segments], c + d1 * radius[segments], tip);
                }
            }
            if (lod == 0)
            {
                // Bryła korzeni z ziemią: płaska, szeroka, ciemna.
                if (variant == 0)
                    b.Blob(1, new Vector3(-0.51f, 0.15f, 0), new Vector3(0.03f, 1.5f, 1.4f), 93, false, 0.6f);
                // Kikuty gałęzi, prostopadle do pnia.
                int stubs = variant == 1 ? 4 : 2;
                for (int k = 0; k < stubs; k++)
                {
                    float x = Rnd(r, -0.3f, 0.4f), ang = Rnd(r, -0.4f, Mathf.PI + 0.4f);
                    var dir = new Vector3(0, Mathf.Sin(ang), Mathf.Cos(ang));
                    var at = new Vector3(x, 0, 0) + dir * Mathf.Lerp(0.5f, 0.38f, x + 0.5f) * 0.8f;
                    b.Limb(0, 4, at, at + dir * Rnd(r, 0.35f, 0.7f), 0.1f, 0.05f);
                }
                // Mech na wierzchu: płaskie, zielone płaty.
                int moss = variant == 1 ? 4 : 2;
                for (int k = 0; k < moss; k++)
                {
                    float x = Rnd(r, -0.4f, 0.35f);
                    b.Tone = new Vector2(Rnd(r, -0.08f, 0.08f), Rnd(r, -0.1f, 0.1f));
                    b.Blob(2, new Vector3(x, Mathf.Lerp(0.5f, 0.38f, x + 0.5f) * 0.95f, Rnd(r, -0.1f, 0.1f)),
                           new Vector3(Rnd(r, 0.06f, 0.12f), 0.13f, 0.28f), 3250 + variant * 10 + k, false, 0.3f);
                }
                b.Tone = Vector2.zero;
            }
            return b.Build("DeadLog" + variant + "_" + lod);
        }

        // Niski pniak: krótki, gruby walec z rozchodzącymi się u dołu korzeniami. Część 2: mech.
        // 3 wersje: złamany, z poszarpanym wierzchem; ścięty piłą, z jasnym przekrojem; spróchniały i omszały.
        static Mesh BuildStump(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(3300 + variant * 7919);
            int sides = lod == 0 ? 8 : 5;
            float top = variant == 1 ? 0.8f : 1f;
            b.Tone = new Vector2(-0.04f, 0);
            b.Cone(0, sides, 0f, top, 0.5f, 0.42f, Rnd(r, 0f, 1f), variant == 1, TrunkGradient);
            if (variant == 1)
            {
                // Jasny przekrój po pile z ciemniejszą obwódką kory.
                b.Tone = new Vector2(0.3f, -0.5f);
                b.Cone(0, sides, top, top + 0.02f, 0.36f, 0.36f);
            }
            else
            {
                b.Tone = new Vector2(0.04f, 0);
                BrokenTop(b, sides, top, 0.42f, 94 + variant, variant == 0 ? 0.5f : 0.25f);
            }
            b.Tone = Vector2.zero;
            if (lod == 0)
            {
                int roots = 3 + variant;
                float start = Rnd(r, 0, 90);
                for (int k = 0; k < roots; k++)
                {
                    float a = (start + k * 360f / roots + Rnd(r, -20, 20)) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    float reach = Rnd(r, 0.75f, 0.95f);
                    var mid = dir * reach * 0.6f + Vector3.up * 0.25f;
                    b.Limb(0, 4, dir * 0.3f + Vector3.up * 0.45f, mid, 0.17f, 0.11f);
                    b.Limb(0, 4, mid, dir * reach + Vector3.up * 0.05f, 0.11f, 0.04f);
                }
                if (variant != 1)
                {
                    int moss = variant == 2 ? 4 : 1;
                    for (int k = 0; k < moss; k++)
                    {
                        float a = Rnd(r, 0, Mathf.PI * 2);
                        var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                        b.Tone = new Vector2(Rnd(r, -0.08f, 0.08f), Rnd(r, -0.1f, 0.1f));
                        b.Blob(2, dir * 0.42f + Vector3.up * Rnd(r, 0.15f, 0.6f), new Vector3(0.16f, 0.14f, 0.16f), 3350 + k, false, 0.35f);
                    }
                    b.Tone = Vector2.zero;
                }
            }
            return b.Build("DeadStump" + variant + "_" + lod);
        }

        // Kamień (i głaz): jedna kanciasta, nieregularna bryła, spłaszczona u dołu przez wkopanie w ziemię.
        static Mesh BuildRock(int lod)
        {
            var b = new MeshBuilder();
            b.Blob(1, new Vector3(0, 0.5f, 0), new Vector3(0.5f, 0.5f, 0.5f), 51, false, lod == 0 ? 0.55f : 0.4f);
            return b.Build("Rock" + lod);
        }

        // Skałka: wysoka, ostra bryła z mniejszą, przytuloną do boku. Daleko jedna bryła.
        static Mesh BuildOutcrop(int lod)
        {
            var b = new MeshBuilder();
            b.Blob(1, new Vector3(0, 0.5f, 0), new Vector3(0.45f, 0.55f, 0.4f), 61, false, 0.6f);
            if (lod < 2)
                b.Blob(1, new Vector3(0.32f, 0.3f, 0.12f), new Vector3(0.3f, 0.32f, 0.28f), 62, false, 0.6f);
            if (lod == 0)
                b.Blob(1, new Vector3(-0.25f, 0.22f, -0.2f), new Vector3(0.24f, 0.22f, 0.26f), 63, false, 0.55f);
            return b.Build("Outcrop" + lod);
        }

        // --- Krzaki (decyzja gracza 2026-12-11: lepsze modele, więcej rodzajów i rozmiarów).
        // Część 0: drewno (gałęzie, pień podrostu), część 1: liście albo igły, część 2: kwiaty.
        // Każdy rodzaj ma 3 wersje kształtu i dwa poziomy szczegółów (z bliska i dalej).

        // Liściasty krzak (leszczyna, kalina): kopuła z kilku brył przy ziemi.
        static Mesh BuildLeafyBush(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(2000 + variant * 7919);
            Crown(b, r, lod, 21 + variant * 50, new Vector3(0, 0.45f, 0), new Vector3(0.52f, 0.42f, 0.52f), 2, 5);
            return b.Build("LeafyBush" + variant + "_" + lod);
        }

        // Kwitnący krzak (głóg, tarnina, dzika róża): szeroki i niski, a na wierzchu drobne kępki kwiatów.
        // droop: gałęzie łukowato zwisają (róża).
        static Mesh BuildFloweringBush(int lod, int variant, float droop, int salt)
        {
            var b = new MeshBuilder();
            var r = new System.Random(salt + variant * 7919);
            var center = new Vector3(0, 0.42f, 0);
            var extent = new Vector3(0.58f, 0.36f, 0.58f);
            Crown(b, r, lod, salt / 10 + variant * 50, center, extent, 2, 5, droop);
            // Kwiaty: kępki na wierzchu i bokach korony, z bliska więcej i drobniej.
            int flowers = lod == 0 ? 9 : 4;
            float size = lod == 0 ? 0.06f : 0.09f;
            b.Tone = Vector2.zero;
            for (int k = 0; k < flowers; k++)
            {
                float a = Rnd(r, 0, Mathf.PI * 2), up = Rnd(r, 0.1f, 0.95f);
                var dir = new Vector3(Mathf.Cos(a) * Mathf.Sqrt(1 - up * up), up, Mathf.Sin(a) * Mathf.Sqrt(1 - up * up));
                var at = center + Vector3.Scale(dir, extent * Rnd(r, 0.92f, 1.05f));
                b.Blob(2, at, new Vector3(size, size * 0.7f, size), salt + k, false, 0.4f);
            }
            return b.Build("FloweringBush" + salt + "_" + variant + "_" + lod);
        }

        // Jałowiec: ciemny, sinawy, wąski i wysoki (kolumna albo stożek) z kilku brył jedna nad drugą.
        static Mesh BuildJuniper(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(2300 + variant * 7919);
            // Wersja 0: smukła kolumna, 1: stożek, 2: szeroki, z dwoma wierzchołkami.
            float width = variant == 0 ? 0.24f : variant == 1 ? 0.32f : 0.38f;
            // Gładki, zwężający się stożek igieł, na nim z bliska kilka wypukłych kęp (nie kulki jedna na drugiej).
            b.Tone = new Vector2(-InnerShade * 0.5f, Rnd(r, -0.04f, 0.04f));
            // Z daleka sam stożek, szerszy, żeby miał obrys razem z kępami.
            b.Cone(1, lod == 0 ? 8 : 5, 0.05f, 1f, lod == 0 ? width * 0.8f : width * 1.35f, 0.02f, Rnd(r, 0f, 1f), true, CrownGradient * 2);
            if (lod == 0)
            {
                int clumps = 9;
                for (int k = 0; k < clumps; k++)
                {
                    float y = Mathf.Lerp(0.18f, 0.78f, k / (float)(clumps - 1)), a = k * 2.4f + Rnd(r, -0.4f, 0.4f);
                    float w = width * (1.05f - y) * 0.9f;
                    var at = new Vector3(Mathf.Cos(a) * w * 0.7f, y, Mathf.Sin(a) * w * 0.7f);
                    b.Tone = new Vector2(Rnd(r, -0.05f, 0.05f) + (y - 0.4f) * 0.15f, Rnd(r, -0.05f, 0.05f));
                    b.Blob(1, at, new Vector3(w * 0.8f, 0.2f, w * 0.8f), 2300 + variant * 10 + k, false, 0.25f, CrownGradient);
                }
                if (variant == 2)
                {
                    // Drugi, niższy wierzchołek z boku.
                    b.Tone = new Vector2(0.02f, 0);
                    b.Offset = new Vector3(width * 0.4f, 0, 0);
                    b.Cone(1, 6, 0.3f, 0.78f, width * 0.5f, 0.02f, 0.3f, false, CrownGradient * 2);
                    b.Offset = Vector3.zero;
                }
            }
            return b.Build("Juniper" + variant + "_" + lod);
        }

        // Kosodrzewina na halach: niska, płożąca się sosna, kilka konarów przy ziemi zakończonych płaskimi kępami igieł.
        static Mesh BuildDwarfPine(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(2400 + variant * 7919);
            int arms = 4 + variant;
            // Środek: niska, szeroka kopa igieł.
            b.Tone = new Vector2(-InnerShade, Rnd(r, -0.05f, 0.05f));
            b.Blob(1, new Vector3(0, 0.32f, 0), new Vector3(0.36f, 0.3f, 0.36f), 2400 + variant, lod == 0, 0.3f, CrownGradient);
            for (int k = 0; k < arms; k++)
            {
                if (lod > 0 && k % 2 == 1)
                    continue;
                float a = (k + Rnd(r, -0.3f, 0.3f)) / arms * Mathf.PI * 2, reach = Rnd(r, 0.3f, 0.42f);
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                // Konar płoży się przy ziemi i podnosi końcem, który okrywa kępa igieł.
                var end = dir * reach + Vector3.up * Rnd(r, 0.3f, 0.4f);
                if (lod == 0)
                {
                    b.Tone = new Vector2(-0.05f, 0);
                    b.Limb(0, 4, dir * 0.08f + Vector3.up * 0.05f, dir * (reach * 0.75f) + Vector3.up * 0.16f, 0.05f, 0.03f);
                }
                b.Tone = new Vector2(Rnd(r, -0.05f, 0.07f), Rnd(r, -0.06f, 0.06f));
                float s = Rnd(r, 0.85f, 1.15f) * (lod == 0 ? 1f : 1.25f);
                b.Blob(1, end, new Vector3(0.26f, 0.24f, 0.26f) * s, 2410 + variant * 10 + k, false, 0.3f, CrownGradient);
            }
            return b.Build("DwarfPine" + variant + "_" + lod);
        }

        // Krzewinki na halach (borówki, brusznice): niski kobierzec drobnych kępek.
        static Mesh BuildHeathShrub(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(2500 + variant * 7919);
            int tufts = lod == 0 ? 7 : 3;
            for (int k = 0; k < tufts; k++)
            {
                float a = Rnd(r, 0, Mathf.PI * 2), dist = k == 0 ? 0 : Rnd(r, 0.15f, 0.42f);
                var at = new Vector3(Mathf.Cos(a) * dist, Rnd(r, 0.25f, 0.4f), Mathf.Sin(a) * dist);
                float s = (lod == 0 ? 0.26f : 0.36f) * Rnd(r, 0.8f, 1.2f);
                b.Tone = new Vector2(Rnd(r, -0.07f, 0.07f), Rnd(r, -0.12f, 0.12f));
                b.Blob(1, at + Vector3.up * (s - 0.3f), new Vector3(s, s, s), 2500 + variant * 10 + k, false, 0.22f, CrownGradient);
            }
            return b.Build("HeathShrub" + variant + "_" + lod);
        }

        // Podrost: młody świerk (cienki pień i trzy piętra igieł) w podszyciu lasu.
        static Mesh BuildSpruceSapling(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(2600 + variant * 7919);
            Trunk(b, 4, 0.3f, 0.035f, 0.02f, false);
            int tiers = lod == 0 ? 3 : 2;
            for (int k = 0; k < tiers; k++)
            {
                float t = tiers == 1 ? 0 : k / (float)(tiers - 1);
                b.Tone = new Vector2(-InnerShade * (1 - t) + Rnd(r, -0.05f, 0.05f), Rnd(r, -0.06f, 0.06f));
                b.Cone(1, lod == 0 ? 7 : 5, Mathf.Lerp(0.12f, 0.55f, t), Mathf.Lerp(0.6f, 1f, t),
                       Mathf.Lerp(0.42f, 0.22f, t) * Rnd(r, 0.9f, 1.1f), 0, Rnd(r, 0f, 1f), lod == 0, CrownGradient);
            }
            return b.Build("SpruceSapling" + variant + "_" + lod);
        }

        // Podrost: młody buk (cienki pień i mała, luźna korona) w podszyciu lasu.
        static Mesh BuildBeechSapling(int lod, int variant)
        {
            var b = new MeshBuilder();
            var r = new System.Random(2700 + variant * 7919);
            Trunk(b, 4, 0.6f, 0.03f, 0.015f, false);
            Crown(b, r, lod, 27 + variant * 50, new Vector3(0, 0.7f, 0), new Vector3(0.3f, 0.26f, 0.3f), 2, 3);
            return b.Build("BeechSapling" + variant + "_" + lod);
        }
    }
}
