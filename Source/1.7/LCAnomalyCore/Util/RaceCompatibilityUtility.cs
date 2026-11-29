using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Defs;
using LCAnomalyCore.ModExtensions;
using LCAnomalyCore.UI;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Util
{
    /// <summary>
    /// 提供全类人种族通用脑叶员工能力自动注入、HAR 穿衣限制软放行以及按穿戴者种族/异种的 E.G.O 贴图路由。
    /// 不对 Humanoid Alien Races（AlienRace.dll）产生编译期硬依赖。
    /// </summary>
    public static class RaceCompatibilityUtility
    {
        private sealed class ResolvedMapping
        {
            public string WornGraphicPath;
            public bool AllowWear;
            public string FallbackBodyType;
        }

        private static readonly string[] EmployeeSurgeryRecipeNames =
        {
            "ExtractCogito",
            "CogitoInjection",
            "ExtractBrainSpinalNerve"
        };

        private static readonly Dictionary<(string race, string apparel), ResolvedMapping> raceMappings =
            new Dictionary<(string race, string apparel), ResolvedMapping>();

        private static readonly Dictionary<(string race, string xenotype, string apparel), ResolvedMapping> raceXenotypeMappings =
            new Dictionary<(string race, string xenotype, string apparel), ResolvedMapping>();

        private static readonly Dictionary<(string xenotype, string apparel), ResolvedMapping> xenotypeMappings =
            new Dictionary<(string xenotype, string apparel), ResolvedMapping>();

        private static readonly Dictionary<string, bool> textureExistsCache =
            new Dictionary<string, bool>();

        /// <summary>
        /// 初始化类人种族员工支持、加载所有 RaceApparelGraphicDef 路由表并按需软挂载 HAR 穿衣放行补丁。
        /// </summary>
        public static void Initialize(Harmony harmony)
        {
            int injected = InjectHumanlikeEmployeeSupport();
            int mappingCount = BuildGraphicMappings();
            bool harPatched = TryPatchHarCanWear(harmony);
            Log.Message($"[LCAnomalyCore] RaceCompatibility initialized: injectedPawnStatus={injected}, graphicMappings={mappingCount}, harCanWearPatched={harPatched}");
        }

        /// <summary>
        /// 判断指定种族是否配置了允许直接穿戴该原版服装的路由规则。
        /// </summary>
        public static bool CanBypassHarWearRestriction(ThingDef apparel, ThingDef race)
        {
            return apparel != null
                && race != null
                && raceMappings.TryGetValue((race.defName, apparel.defName), out ResolvedMapping mapping)
                && mapping.AllowWear;
        }

        /// <summary>
        /// 尝试根据穿戴者的种族或 Biotech 异种解析专属 E.G.O 穿戴贴图。
        /// 仅当存在明确映射且目标贴图实际存在时返回 true，否则返回 false 以平滑回退原版渲染逻辑。
        /// </summary>
        public static bool TryResolveGraphicRecord(Apparel apparel, BodyTypeDef bodyType, bool forStatue, out ApparelGraphicRecord rec)
        {
            rec = new ApparelGraphicRecord(null, null);
            if (apparel?.def?.apparel == null || apparel.Wearer?.def == null)
            {
                return false;
            }

            ResolvedMapping mapping = FindMapping(apparel.Wearer, apparel.def.defName);
            if (mapping == null || mapping.WornGraphicPath.NullOrEmpty())
            {
                return false;
            }

            if (bodyType == null)
            {
                bodyType = BodyTypeDefOf.Male;
            }

            bool needsBodyType = apparel.def.apparel.LastLayer != RimWorld.ApparelLayerDefOf.Overhead
                && apparel.def.apparel.LastLayer != RimWorld.ApparelLayerDefOf.EyeCover
                && !apparel.RenderAsPack()
                && mapping.WornGraphicPath != BaseContent.PlaceholderImagePath
                && mapping.WornGraphicPath != BaseContent.PlaceholderGearImagePath;

            string resolvedFullPath;
            if (!needsBodyType)
            {
                if (!HasMultiTexture(mapping.WornGraphicPath))
                {
                    return false;
                }
                resolvedFullPath = mapping.WornGraphicPath;
            }
            else
            {
                string candidate = mapping.WornGraphicPath + "_" + bodyType.defName;
                if (HasMultiTexture(candidate))
                {
                    resolvedFullPath = candidate;
                }
                else if (!mapping.FallbackBodyType.NullOrEmpty())
                {
                    string fallbackCandidate = mapping.WornGraphicPath + "_" + mapping.FallbackBodyType;
                    if (!HasMultiTexture(fallbackCandidate))
                    {
                        return false;
                    }
                    resolvedFullPath = fallbackCandidate;
                }
                else
                {
                    return false;
                }
            }

            Shader shader = ShaderDatabase.Cutout;
            if (!forStatue)
            {
                if (apparel.StyleDef?.graphicData?.shaderType != null)
                {
                    shader = apparel.StyleDef.graphicData.shaderType.Shader;
                }
                else if ((apparel.StyleDef == null && apparel.def.apparel.useWornGraphicMask)
                    || (apparel.StyleDef != null && apparel.StyleDef.UseWornGraphicMask))
                {
                    shader = ShaderDatabase.CutoutComplex;
                }
            }

            Vector2 drawSize = apparel.def.graphicData != null ? apparel.def.graphicData.drawSize : Vector2.one;
            Graphic graphic = GraphicDatabase.Get<Graphic_Multi>(resolvedFullPath, shader, drawSize, apparel.DrawColor);
            rec = new ApparelGraphicRecord(graphic, apparel);
            return true;
        }

        private static int InjectHumanlikeEmployeeSupport()
        {
            int injected = 0;
            FieldInfo allRecipesCachedField = AccessTools.Field(typeof(ThingDef), "allRecipesCached");
            InspectTabBase statusTabInstance = InspectTabManager.GetSharedInstance(typeof(ITab_PawnStatus));
            var surgeryRecipes = new List<RecipeDef>();
            foreach (string recipeName in EmployeeSurgeryRecipeNames)
            {
                RecipeDef recipe = DefDatabase<RecipeDef>.GetNamedSilentFail(recipeName);
                if (recipe != null)
                {
                    surgeryRecipes.Add(recipe);
                }
            }

            foreach (ThingDef def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (def?.race == null
                    || def.category != ThingCategory.Pawn
                    || def.thingClass == null
                    || !typeof(Pawn).IsAssignableFrom(def.thingClass)
                    || !def.race.Humanlike
                    || def.race.IsMechanoid)
                {
                    continue;
                }
                if (def.GetCompProperties<CompProperties_Abnormality>() != null || def.HasModExtension<ModExtension_AbnormalityCategory>())
                {
                    continue;
                }

                if (def.comps == null)
                {
                    def.comps = new List<CompProperties>();
                }
                if (def.GetCompProperties<CompProperties_PawnStatus>() == null)
                {
                    def.comps.Add(new CompProperties_PawnStatus
                    {
                        statusNumMax = 100,
                        initialRange_Fortitude = new IntRange(17, 20),
                        initialRange_Prudence = new IntRange(17, 20),
                        initialRange_Temperance = new IntRange(17, 20),
                        initialRange_Justice = new IntRange(17, 20)
                    });
                    injected++;
                }

                if (def.inspectorTabs == null)
                {
                    def.inspectorTabs = new List<Type>();
                }
                if (!def.inspectorTabs.Contains(typeof(ITab_PawnStatus)))
                {
                    def.inspectorTabs.Add(typeof(ITab_PawnStatus));
                }

                if (def.inspectorTabsResolved == null)
                {
                    def.inspectorTabsResolved = new List<InspectTabBase>();
                }
                if (statusTabInstance != null && !def.inspectorTabsResolved.Contains(statusTabInstance))
                {
                    def.inspectorTabsResolved.Add(statusTabInstance);
                }

                if (def.race.IsFlesh && surgeryRecipes.Count > 0)
                {
                    if (def.recipes == null)
                    {
                        def.recipes = new List<RecipeDef>();
                    }
                    bool recipeAdded = false;
                    foreach (RecipeDef recipe in surgeryRecipes)
                    {
                        if (!def.recipes.Contains(recipe))
                        {
                            def.recipes.Add(recipe);
                            recipeAdded = true;
                        }
                    }
                    if (recipeAdded)
                    {
                        allRecipesCachedField?.SetValue(def, null);
                    }
                }
            }

            return injected;
        }

        private static int BuildGraphicMappings()
        {
            raceMappings.Clear();
            raceXenotypeMappings.Clear();
            xenotypeMappings.Clear();
            textureExistsCache.Clear();

            int count = 0;
            foreach (RaceApparelGraphicDef def in DefDatabase<RaceApparelGraphicDef>.AllDefsListForReading)
            {
                if (def?.entries == null || def.entries.Count == 0)
                {
                    continue;
                }

                bool hasRace = !def.raceDefName.NullOrEmpty();
                bool hasXenotype = !def.xenotypeDefName.NullOrEmpty();
                if (!hasRace && !hasXenotype)
                {
                    continue;
                }

                foreach (RaceApparelGraphicEntry entry in def.entries)
                {
                    if (entry == null || entry.apparelDefName.NullOrEmpty() || entry.wornGraphicPath.NullOrEmpty())
                    {
                        continue;
                    }

                    var resolved = new ResolvedMapping
                    {
                        WornGraphicPath = entry.wornGraphicPath,
                        AllowWear = def.allowWear && entry.allowWear,
                        FallbackBodyType = !entry.fallbackBodyType.NullOrEmpty() ? entry.fallbackBodyType : def.defaultFallbackBodyType
                    };

                    if (hasRace && hasXenotype)
                    {
                        raceXenotypeMappings[(def.raceDefName, def.xenotypeDefName, entry.apparelDefName)] = resolved;
                    }
                    else if (hasXenotype)
                    {
                        xenotypeMappings[(def.xenotypeDefName, entry.apparelDefName)] = resolved;
                    }
                    else
                    {
                        raceMappings[(def.raceDefName, entry.apparelDefName)] = resolved;
                    }

                    count++;
                }
            }

            return count;
        }

        private static bool TryPatchHarCanWear(Harmony harmony)
        {
            if (harmony == null)
            {
                return false;
            }

            Type rrsType = AccessTools.TypeByName("AlienRace.RaceRestrictionSettings");
            MethodInfo canWear = rrsType != null
                ? AccessTools.Method(rrsType, "CanWear", new[] { typeof(ThingDef), typeof(ThingDef) })
                : null;
            if (canWear == null)
            {
                return false;
            }

            harmony.Patch(canWear, postfix: new HarmonyMethod(typeof(RaceCompatibilityUtility), nameof(HarCanWearPostfix)));
            return true;
        }

        private static void HarCanWearPostfix(ThingDef apparel, ThingDef race, ref bool __result)
        {
            if (__result || apparel == null || race == null)
            {
                return;
            }

            if (CanBypassHarWearRestriction(apparel, race))
            {
                __result = true;
            }
        }

        private static ResolvedMapping FindMapping(Pawn wearer, string apparelDefName)
        {
            string raceDefName = wearer.def.defName;
            string xenotypeDefName = ModsConfig.BiotechActive ? wearer.genes?.Xenotype?.defName : null;

            if (!xenotypeDefName.NullOrEmpty())
            {
                if (raceXenotypeMappings.TryGetValue((raceDefName, xenotypeDefName, apparelDefName), out ResolvedMapping bothMatch))
                {
                    return bothMatch;
                }
                if (xenotypeMappings.TryGetValue((xenotypeDefName, apparelDefName), out ResolvedMapping xenoMatch))
                {
                    return xenoMatch;
                }
            }

            return raceMappings.TryGetValue((raceDefName, apparelDefName), out ResolvedMapping raceMatch) ? raceMatch : null;
        }

        private static bool HasMultiTexture(string basePath)
        {
            if (basePath.NullOrEmpty())
            {
                return false;
            }

            if (textureExistsCache.TryGetValue(basePath, out bool exists))
            {
                return exists;
            }

            exists = ContentFinder<Texture2D>.Get(basePath + "_south", reportFailure: false) != null
                || ContentFinder<Texture2D>.Get(basePath, reportFailure: false) != null;
            textureExistsCache[basePath] = exists;
            return exists;
        }
    }
}
