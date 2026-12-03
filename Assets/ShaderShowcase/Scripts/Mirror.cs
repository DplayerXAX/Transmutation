using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// renders the scene again from the other side of the water
// put it on the lake, the lake's layer is not drawn in the mirror
[DefaultExecutionOrder(2000)]
public class Mirror : MonoBehaviour
{
    [Range(0.25f, 1)] public float resolution = 0.5f;

    Camera mirrorCam;
    RenderTexture mirrorTex;

    void LateUpdate()
    {
        Render(Camera.main);
    }

    public void Render(Camera main)
    {
        if (main == null) return;

        MakeTexture(main);
        if (mirrorCam == null) MakeCamera();

        mirrorCam.CopyFrom(main);
        mirrorCam.enabled = false;
        mirrorCam.cullingMask = main.cullingMask & ~(1 << gameObject.layer);
        mirrorCam.clearFlags = CameraClearFlags.SolidColor;
        mirrorCam.backgroundColor = Color.black;
        mirrorCam.targetTexture = mirrorTex;

        // flip the view across the water, y becomes 2 * height - y
        float height = transform.position.y;
        Matrix4x4 reflection = Matrix4x4.identity;
        reflection.m11 = -1;
        reflection.m13 = 2 * height;
        mirrorCam.worldToCameraMatrix = main.worldToCameraMatrix * reflection;
        mirrorCam.transform.position = reflection.MultiplyPoint(main.transform.position);

        // use the water as the near plane so nothing above it gets drawn
        Vector3 point = new Vector3(0, height - 0.02f, 0);
        Vector3 camPoint = mirrorCam.worldToCameraMatrix.MultiplyPoint(point);
        Vector3 camNormal = mirrorCam.worldToCameraMatrix.MultiplyVector(Vector3.down).normalized;
        Vector4 clipPlane = new Vector4(camNormal.x, camNormal.y, camNormal.z, -Vector3.Dot(camPoint, camNormal));
        mirrorCam.ResetProjectionMatrix();
        mirrorCam.projectionMatrix = mirrorCam.CalculateObliqueMatrix(clipPlane);

        // the flip turns every triangle around, so culling has to flip too
        bool oldCulling = GL.invertCulling;
        GL.invertCulling = true;
        Shader.SetGlobalFloat("_mirrorPass", 1);

        var request = new UniversalRenderPipeline.SingleCameraRequest();
        request.destination = mirrorTex;
        if (RenderPipeline.SupportsRenderRequest(mirrorCam, request))
            RenderPipeline.SubmitRenderRequest(mirrorCam, request);

        Shader.SetGlobalFloat("_mirrorPass", 0);
        GL.invertCulling = oldCulling;

        Shader.SetGlobalTexture("_mirrorTex", mirrorTex);
    }

    void MakeTexture(Camera main)
    {
        int w = Mathf.Max(64, (int)(main.pixelWidth * resolution));
        int h = Mathf.Max(64, (int)(main.pixelHeight * resolution));
        if (mirrorTex != null && mirrorTex.width == w && mirrorTex.height == h) return;

        ClearTexture();
        mirrorTex = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR);
        mirrorTex.name = "mirror";
    }

    void MakeCamera()
    {
        var go = new GameObject("mirror camera");
        go.hideFlags = HideFlags.HideAndDontSave;
        mirrorCam = go.AddComponent<Camera>();

        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = false;
        data.renderShadows = false;
        data.requiresDepthOption = CameraOverrideOption.Off;
        data.requiresColorOption = CameraOverrideOption.Off;
    }

    void ClearTexture()
    {
        if (mirrorTex == null) return;
        mirrorTex.Release();
        DestroyImmediate(mirrorTex);
    }

    void OnDisable()
    {
        if (mirrorCam != null) DestroyImmediate(mirrorCam.gameObject);
        ClearTexture();
        Shader.SetGlobalFloat("_mirrorPass", 0);
    }
}
