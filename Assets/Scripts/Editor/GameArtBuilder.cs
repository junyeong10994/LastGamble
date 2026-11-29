using System;
using LastGamble.Core;
using LastGamble.Data;
using LastGamble.Presentation;
using UnityEditor;
using UnityEngine;

namespace LastGamble.EditorTools
{
    /// <summary>빌더가 만든 머티리얼·에셋 묶음.</summary>
    internal sealed class GameArt
    {
        public Material Lit;
        public Material CardFace;
        public Material CardEdge;
        public Material Flame;
        public Material Wax;
        public Material Wood;
        public Material Cloth;
        public Material Floor;
        public Material DarkWood;
        public Material Metal;
        public Material Bulb;
        public Material Skin;
        public Material PaleSkin;
        public Material Hair;
        public Material GreyHair;
        public Material Cardigan;
        public Material Leather;
        public Material Suit;
        public Material Shirt;
        public Material Robe;
        public Material Void;
        public Material EyeGlow;
        public Material Smoke;
        public CardArt CardArt;

        // 포커 테이블·조명 (플레이테스트 후 교체)
        public Material Felt;
        public Material RailLeather;
        public Material TableWood;
        public Material Brass;
        public Material LampShade;
        public Material LampInner;
    }

    /// <summary>
    /// 로파이 텍스처(PNG)와 URP 머티리얼을 만든다. 이미 있으면 같은 파일을 갱신하므로 GUID(참조)가 유지된다.
    /// </summary>
    internal static class GameArtBuilder
    {
        public const string MaterialsDir = "Assets/Art/Materials";
        public const string TexturesDir = "Assets/Art/Textures";
        public const string CardTexturesDir = "Assets/Art/Textures/Cards";
        public const string DataDir = "Assets/Data";

        private static Shader s_lit;
        private static Shader s_unlit;

        public static GameArt Build()
        {
            BuildUtil.EnsureFolder(MaterialsDir);
            BuildUtil.EnsureFolder(CardTexturesDir);
            BuildUtil.EnsureFolder(DataDir);
            BuildUtil.EnsureFolder("Assets/Art/Models");

            s_lit = Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("URP Lit 셰이더를 찾을 수 없다.");
            s_unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? throw new InvalidOperationException("URP Unlit 셰이더를 찾을 수 없다.");

            Texture2D cloth = BuildUtil.SaveTexture(PixelArt.CreateCloth(), TexturesDir + "/Cloth.png", TextureWrapMode.Repeat);
            Texture2D wood = BuildUtil.SaveTexture(PixelArt.CreateWood(), TexturesDir + "/Wood.png", TextureWrapMode.Repeat);
            Texture2D floor = BuildUtil.SaveTexture(PixelArt.CreateFloor(), TexturesDir + "/Floor.png", TextureWrapMode.Repeat);

            var art = new GameArt
            {
                Lit = Lit("LG_Lit", Color.white),
                CardFace = Emissive("LG_CardFace", new Color(0.34f, 0.33f, 0.31f)),
                CardEdge = Lit("LG_CardEdge", new Color(0.72f, 0.68f, 0.6f)),
                Flame = Unlit("LG_Flame", new Color(1f, 0.66f, 0.25f)),
                Wax = Lit("LG_Wax", new Color(0.82f, 0.77f, 0.64f), 0.3f),
                Wood = Lit("LG_Wood", Color.white, 0.2f, wood, new Vector2(3f, 2f)),
                Cloth = Lit("LG_Cloth", Color.white, 0.05f, cloth, new Vector2(4f, 3f)),
                Floor = Lit("LG_Floor", new Color(0.7f, 0.7f, 0.7f), 0.1f, floor, new Vector2(12f, 12f)),
                DarkWood = Lit("LG_DarkWood", new Color(0.16f, 0.11f, 0.08f), 0.2f),
                Metal = Lit("LG_Metal", new Color(0.24f, 0.21f, 0.17f), 0.45f, null, null, 0.6f),
                Bulb = Unlit("LG_Bulb", new Color(1f, 0.9f, 0.7f)),
                Skin = Lit("LG_Skin", new Color(0.6f, 0.52f, 0.46f), 0.25f),
                PaleSkin = Lit("LG_PaleSkin", new Color(0.62f, 0.6f, 0.55f), 0.25f),
                Hair = Lit("LG_Hair", new Color(0.07f, 0.05f, 0.05f), 0.3f),
                GreyHair = Lit("LG_GreyHair", new Color(0.45f, 0.44f, 0.42f), 0.3f),
                Cardigan = Lit("LG_Cardigan", new Color(0.42f, 0.3f, 0.36f), 0.1f),
                Leather = Lit("LG_Leather", new Color(0.07f, 0.07f, 0.08f), 0.55f),
                Suit = Lit("LG_Suit", new Color(0.27f, 0.27f, 0.3f), 0.2f),
                Shirt = Lit("LG_Shirt", new Color(0.8f, 0.78f, 0.74f), 0.2f),
                Robe = Lit("LG_Robe", new Color(0.03f, 0.03f, 0.035f), 0.1f),
                Void = Unlit("LG_Void", Color.black),
                EyeGlow = Unlit("LG_EyeGlow", new Color(0.95f, 0.1f, 0.05f)),
            };

            art.Smoke = SmokeMaterial(BuildUtil.SaveTexture(PixelArt.CreateSmoke(), TexturesDir + "/Smoke.png", TextureWrapMode.Clamp, true));
            art.CardArt = BuildCardArt();

            Texture2D felt = BuildUtil.SaveTexture(TableModelBuilder.PaintFelt(), TexturesDir + "/Felt.png", TextureWrapMode.Clamp);
            Texture2D leather = BuildUtil.SaveTexture(TableModelBuilder.PaintRailLeather(), TexturesDir + "/RailLeather.png", TextureWrapMode.Repeat);
            art.Felt = Lit("LG_Felt", Color.white, 0.04f, felt);
            art.RailLeather = Lit("LG_RailLeather", Color.white, 0.32f, leather, new Vector2(1f, 1f));
            art.TableWood = Lit("LG_TableWood", new Color(0.42f, 0.36f, 0.33f), 0.18f, wood, new Vector2(4f, 1f));
            art.Brass = Lit("LG_Brass", new Color(0.34f, 0.27f, 0.13f), 0.45f, null, null, 0.6f);
            art.LampShade = Lit("LG_LampShade", new Color(0.2f, 0.18f, 0.15f), 0.4f, null, null, 0.5f);
            art.LampInner = Unlit("LG_LampInner", new Color(0.32f, 0.24f, 0.15f));
            AssetDatabase.SaveAssets();
            return art;
        }

        /// <summary>앞뒷면을 모두 그리는 머티리얼 (얇은 천: 후드, 옷자락).</summary>
        internal static Material DoubleSided(Material material)
        {
            material.SetFloat("_Cull", 0f);
            material.doubleSidedGI = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>텍스처를 입힌 Lit 머티리얼 (캐릭터 빌더용).</summary>
        internal static Material TexturedLit(string name, Texture2D texture, float smoothness = 0.15f, Color? tint = null)
        {
            return Lit(name, tint ?? Color.white, smoothness, texture);
        }

        internal static Material Solid(string name, Color color, float smoothness = 0.15f, float metallic = 0f)
        {
            return Lit(name, color, smoothness, null, null, metallic);
        }

        internal static Material Glow(string name, Color color)
        {
            return Unlit(name, color);
        }

        /// <summary>반투명 연기 파티클 머티리얼 (URP Particles/Unlit, 알파 블렌딩).</summary>
        private static Material SmokeMaterial(Texture2D texture)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? throw new InvalidOperationException("URP Particles/Unlit 셰이더를 찾을 수 없다.");
            Material material = BuildUtil.GetOrCreateMaterial(MaterialsDir + "/LG_Smoke.mat", shader);
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", new Color(0.7f, 0.68f, 0.66f, 0.6f));
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static CardArt BuildCardArt()
        {
            var faces = new Texture2D[Card.TotalCount];
            Texture2D reaperFace = null;
            foreach (Card card in Card.All)
            {
                if (card.IsReaper)
                {
                    if (reaperFace == null)
                    {
                        reaperFace = BuildUtil.SaveTexture(PixelArt.CreateCardFace(card), CardTexturesDir + "/Card_Reaper.png", TextureWrapMode.Clamp);
                    }

                    faces[card.Id] = reaperFace;
                }
                else
                {
                    faces[card.Id] = BuildUtil.SaveTexture(PixelArt.CreateCardFace(card), CardTexturesDir + "/Card_" + card + ".png", TextureWrapMode.Clamp);
                }
            }

            Texture2D back = BuildUtil.SaveTexture(PixelArt.CreateCardBack(), CardTexturesDir + "/Card_Back.png", TextureWrapMode.Clamp);
            var cardArt = BuildUtil.GetOrCreateAsset<CardArt>(DataDir + "/CardArt.asset");
            cardArt.SetTextures(faces, back);
            EditorUtility.SetDirty(cardArt);
            return cardArt;
        }

        private static Material Lit(string name, Color color, float smoothness = 0.15f, Texture2D texture = null, Vector2? tiling = null, float metallic = 0f)
        {
            Material material = BuildUtil.GetOrCreateMaterial(MaterialsDir + "/" + name + ".mat", s_lit);
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            material.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>어두운 곳에서도 카드가 읽히도록 약하게 스스로 빛나는 머티리얼 (_EMISSION 변형이 빌드에 포함되게 에셋으로 둔다).</summary>
        private static Material Emissive(string name, Color emission)
        {
            Material material = Lit(name, Color.white, 0.1f);
            material.SetColor("_EmissionColor", emission);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Unlit(string name, Color color)
        {
            Material material = BuildUtil.GetOrCreateMaterial(MaterialsDir + "/" + name + ".mat", s_unlit);
            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
