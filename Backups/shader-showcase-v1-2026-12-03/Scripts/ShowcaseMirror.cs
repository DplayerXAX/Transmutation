using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Planar reflection for the ceiling lake (same method as the game's MirrorPool): the main view is reflected in the
/// lake's plane, clipped at the water with an oblique near plane, and rendered once a frame at part resolution.
/// </summary>
[DefaultExecutionOrder(2000)]
public sealed class ShowcaseMirror : MonoBehaviour
{
    [Range(0.25f, 1f)] public float resolution = 0.5f;
    private Camera cam;
    private RenderTexture texture;

    private void OnDisable()
    {
        if (cam != null) DestroyImmediate(cam.gameObject);
        if (texture != null) { texture.Release(); DestroyImmediate(texture); }
        Shader.SetGlobalFloat("_ScMirrorPass", 0f);
    }

    private void LateUpdate() => Render(Camera.main);

    public void Render(Camera main)
    {
        if (main == null) return;
        int w = Mathf.Max(64, (int)(main.pixelWidth * resolution)), h = Mathf.Max(64, (int)(main.pixelHeight * resolution));
        if (texture == null || texture.width != w || texture.height != h)
        {
            if (texture != null) { texture.Release(); DestroyImmediate(texture); }
            texture = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { name = "Showcase mirror" };
        }
        if (cam == null)
        {
            var go = new GameObject("Showcase mirror camera") { hideFlags = HideFlags.HideAndDontSave };
            cam = go.AddComponent<Camera>();
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresDepthOption = CameraOverrideOption.Off;
            data.requiresColorOption = CameraOverrideOption.Off;
        }
        cam.CopyFrom(main);
        cam.enabled = false;
        cam.cullingMask = main.cullingMask & ~(1 << gameObject.layer);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.targetTexture = texture;

        float y = transform.position.y;
        Vector3 n = Vector3.down, at = new Vector3(0f, y, 0f);
        Matrix4x4 reflect = Matrix4x4.identity;
        reflect.m11 = -1f;
        reflect.m13 = 2f * y;
        cam.worldToCameraMatrix = main.worldToCameraMatrix * reflect;
        cam.transform.position = reflect.MultiplyPoint(main.transform.position);
        Vector3 cp = cam.worldToCameraMatrix.MultiplyPoint(at + n * 0.02f);
        Vector3 cn = cam.worldToCameraMatrix.MultiplyVector(n).normalized;
        cam.ResetProjectionMatrix();
        cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));

        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = texture };
        bool invert = GL.invertCulling;
        GL.invertCulling = true;
        Shader.SetGlobalFloat("_ScMirrorPass", 1f);
        if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
        Shader.SetGlobalFloat("_ScMirrorPass", 0f);
        GL.invertCulling = invert;
        Shader.SetGlobalTexture("_ScMirrorTex", texture);
    }
}
