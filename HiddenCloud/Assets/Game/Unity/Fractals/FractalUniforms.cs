using UnityEngine;

namespace Game.Unity
{
    /// <summary>
    /// The CPU side of the Fractal shader's slot arrays: slot 0 = background, 1 = morph partner,
    /// 2..7 = lenses. Shared by the in-game renderer and the icon baker so both fill the shader the same way.
    /// </summary>
    public sealed class FractalUniforms
    {
        /// <summary>Radial frequency of the log-polar tunnel; the renderer and the icon baker must agree.</summary>
        public const float RadialFrequency = 2.8f;
        public const int Slots = 8;
        public const int FirstLens = 2;
        public const int LensCount = Slots - FirstLens;

        static readonly int LensPosId = Shader.PropertyToID("_LensPos");
        static readonly int LensExtraId = Shader.PropertyToID("_LensExtra");
        static readonly int M0Id = Shader.PropertyToID("_M0");
        static readonly int M1Id = Shader.PropertyToID("_M1");
        static readonly int M2Id = Shader.PropertyToID("_M2");
        static readonly int M3Id = Shader.PropertyToID("_M3");
        static readonly int M4Id = Shader.PropertyToID("_M4");

        public readonly Vector4[] LensPos = new Vector4[Slots];
        public readonly Vector4[] LensExtra = new Vector4[Slots];
        readonly Vector4[] _m0 = new Vector4[Slots];
        readonly Vector4[] _m1 = new Vector4[Slots];
        readonly Vector4[] _m2 = new Vector4[Slots];
        readonly Vector4[] _m3 = new Vector4[Slots];
        readonly Vector4[] _m4 = new Vector4[Slots];

        public void SetMotif(int slot, in FractalParams p)
        {
            p.Pack(out _m0[slot], out _m1[slot], out _m2[slot], out _m3[slot], out _m4[slot]);
        }

        /// <summary>Slot 1: a full-screen partner the background is morphing toward (weight = morph fraction).</summary>
        public void SetMorphPartner(in FractalParams p, float weight)
        {
            SetMotif(1, p);
            LensPos[1] = new Vector4(0f, 0f, 1000f, weight);
            LensExtra[1] = Vector4.zero;
        }

        public void SetLens(int index, in FractalParams p, Vector2 centre, float radius, float weight, float pulse)
        {
            var slot = FirstLens + index;
            SetMotif(slot, p);
            LensPos[slot] = new Vector4(centre.x, centre.y, radius, weight);
            LensExtra[slot] = new Vector4(pulse, 0f, 0f, 0f);
        }

        public void ClearLensesFrom(int index)
        {
            for (var i = index; i < LensCount; i++)
            {
                LensPos[FirstLens + i] = Vector4.zero;
                LensExtra[FirstLens + i] = Vector4.zero;
            }
        }

        public void Upload(Material mat)
        {
            mat.SetVectorArray(LensPosId, LensPos);
            mat.SetVectorArray(LensExtraId, LensExtra);
            mat.SetVectorArray(M0Id, _m0);
            mat.SetVectorArray(M1Id, _m1);
            mat.SetVectorArray(M2Id, _m2);
            mat.SetVectorArray(M3Id, _m3);
            mat.SetVectorArray(M4Id, _m4);
        }
    }
}
