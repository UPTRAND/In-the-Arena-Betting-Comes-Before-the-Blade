#if UNITY_6000_0_OR_NEWER
using UnityEngine;
using UnityEngine.Rendering;

namespace InTheArena.Unit
{
    /// <summary>Shared unlit ellipse at the ground anchor, independent of the airborne visual root.</summary>
    public sealed class UnitGroundShadowPresenter
    {
        private const float GroundOffset = 0.04f;
        private static Mesh s_QuadMesh;
        private static Material s_Material;

        private readonly Transform m_Transform;
        private readonly MeshRenderer m_Renderer;
        private Vector3 m_GroundScale;
        private float m_MinimumScale;
        private float m_ShrinkHeight;

        public UnitGroundShadowPresenter(Transform groundAnchor)
        {
            var shadow = new GameObject("GroundShadow_Runtime");
            shadow.layer = groundAnchor.gameObject.layer;
            m_Transform = shadow.transform;
            m_Transform.SetParent(groundAnchor, false);
            m_Transform.localPosition = Vector3.up * GroundOffset;
            shadow.AddComponent<MeshFilter>().sharedMesh = GetQuadMesh();
            m_Renderer = shadow.AddComponent<MeshRenderer>();
            if (s_Material == null) s_Material = Resources.Load<Material>("UnitGroundShadow");
            m_Renderer.sharedMaterial = s_Material;
            m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
            m_Renderer.receiveShadows = false;
            m_Renderer.lightProbeUsage = LightProbeUsage.Off;
            m_Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        public void Configure(Vector2 size, float minimumScale, float shrinkHeight,
            int sortingLayerId, int sortingOrder)
        {
            m_GroundScale = new Vector3(Mathf.Max(0.01f, size.x), 1f, Mathf.Max(0.01f, size.y));
            m_MinimumScale = Mathf.Clamp(minimumScale, 0.01f, 1f);
            m_ShrinkHeight = Mathf.Max(0.01f, shrinkHeight);
            m_Renderer.sortingLayerID = sortingLayerId;
            m_Renderer.sortingOrder = sortingOrder;
        }

        public void PresentHeight(float height)
        {
            if (m_Transform == null) return;
            float fraction = Mathf.Clamp01(Mathf.Max(0f, height) / m_ShrinkHeight);
            float scale = Mathf.Lerp(1f, m_MinimumScale, fraction);
            m_Transform.localScale = new Vector3(m_GroundScale.x * scale, 1f, m_GroundScale.z * scale);
        }

        /// <summary>Keep the long axis horizontal in the camera view while staying flat on the ground.</summary>
        public void AlignToCamera(Quaternion cameraRotation)
        {
            if (m_Transform != null)
                m_Transform.rotation = Quaternion.Euler(0f, cameraRotation.eulerAngles.y, 0f);
        }

        private static Mesh GetQuadMesh()
        {
            if (s_QuadMesh != null) return s_QuadMesh;
            s_QuadMesh = new Mesh
            {
                name = "UnitGroundShadowQuad",
                hideFlags = HideFlags.HideAndDontSave,
                vertices = new[]
                {
                    new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f),
                    new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f)
                },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            s_QuadMesh.RecalculateBounds();
            s_QuadMesh.UploadMeshData(true);
            return s_QuadMesh;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSharedResources()
        {
            if (s_QuadMesh != null) Object.Destroy(s_QuadMesh);
            s_QuadMesh = null;
            s_Material = null;
        }
    }
}
#endif
