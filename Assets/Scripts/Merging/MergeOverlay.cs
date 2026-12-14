using UnityEngine;

// A single generated texture per swatch. No canvas or inventory slots are required.
public sealed class MergeOverlay : MonoBehaviour
{
    static readonly Color[] Palette = {
        new(1,0.42f,0.22f), new(0.39f,0.96f,0.8f), new(0.98f,0.63f,0.92f),
        new(0.32f,0.26f,0.43f), new(0.31f,0.83f,1),
        new(0.38f,0.85f,0.18f), new(0.26f,0.21f,0.73f), new(1,0.88f,0.24f), new(0.17f,0.28f,0.44f), new(0.72f,0.32f,0.1f),
        new(0.1f,0.52f,0.96f), new(0.61f,0.13f,0.63f), new(0.99f,0.15f,0.04f), new(0.48f,0.58f,0.65f), new(0.15f,0.81f,0.72f),
        new(0.08f,0.08f,0.15f,0.5f)
    };
    static int Empty => Palette.Length-1;
    internal static Color Tint(MergeProperty p) => Palette[(int)p];
    readonly Texture2D[] balls = new Texture2D[Palette.Length];
    readonly Texture2D[] edges = new Texture2D[Empty];
    PlayerMergeController merge;
    float inserted = -2, removed = -2, impact = -2;
    int shifted, lost;

    void Awake()
    {
        merge = GetComponent<PlayerMergeController>();
        for (int i = 0; i < balls.Length; i++)
        {
            balls[i] = Texture(i, false);
            if (i < Empty) edges[i] = Texture(i, true);
        }
    }

    static Texture2D Texture(int index, bool edge)
    {
        int width = edge ? 96 : 64, height = edge ? 256 : 64;
        var tex = new Texture2D(width,height,TextureFormat.RGBA32,false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float u = (x+0.5f)/width, v = (y+0.5f)/height;
            float r = Vector2.Distance(new Vector2(u,v), Vector2.one*0.5f)*2;
            float noise = Mathf.PerlinNoise(u*7,v*9);
            float detail = index switch
            {
                0 => noise > 0.62f ? 1 : 0,
                1 => Mathf.Pow(Mathf.Abs(Mathf.Sin(v*25+noise*7)), 9),
                2 => Mathf.PerlinNoise(u*4,v*90),
                3 => Mathf.Repeat(v*12+noise*3,1),
                4 => Mathf.Abs(Mathf.Sin(u*21+noise*6)) < 0.18f ? 1 : 0,
                5 => Mathf.Repeat((u+v)*5,1),
                6 => Mathf.Repeat(Mathf.Abs(u-0.5f)*6+v*4,1),
                7 => Mathf.Pow(1-Mathf.Clamp01(r),2)*2,
                8 => Mathf.Repeat((u-v)*4,1),
                9 => Mathf.Repeat(r*4,1),
                10 => Mathf.Repeat(v*5+Mathf.Sin(u*16),1),
                11 => Mathf.Repeat(u*6+Mathf.Sin(v*8),1),
                12 => Mathf.Pow(noise,3)*3,
                13 => Mathf.Abs(Mathf.Sin(Mathf.Atan2(v-0.5f,u-0.5f)*3+r*5)),
                14 => Mathf.Repeat(v*8,1),
                _ => 0
            };
            var c = Color.Lerp(Palette[index], Color.white, detail*0.55f);
            if (edge) c.a = (1-u)*(1-u)*(0.32f+detail*0.6f);
            else
            {
                if (r > 0.88f) c = new Color(1,1,1,0.73f);
                else c *= new Color(0.6f+v*0.58f,0.6f+v*0.58f,0.6f+v*0.58f,1);
                c.a *= Mathf.Clamp01((1-r)*25);
            }
            tex.SetPixel(x,y,c);
        }
        tex.Apply(false,true);
        return tex;
    }

    public void Inserted(int old) { inserted = Time.time; shifted = old < 0 ? 5 : old; }
    public void Removed(MergeProperty p) { removed = Time.time; lost = (int)p; }
    public void Impact() => impact = Time.time;

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !merge.Settings.merging || WorldDebugMenu.IsOpen) return;
        var before = GUI.color;
        float size = Mathf.Clamp(Screen.height * 0.044f,24,55);
        float step = size * 1.26f;
        float left = (Screen.width - step*(merge.Settings.capacity-1) - size)/2;
        float y = Screen.height - size*(merge.Settings.pickup ? 3.7f : 2.2f);
        float slide = 1-Mathf.SmoothStep(0,1,(Time.time-inserted)*4);
        float pulse = Mathf.Clamp01(1-(Time.time-impact)*4);
        for (int i = 0; i < merge.Settings.capacity; i++)
        {
            int p = i < merge.Order.Count ? (int)merge.Order[i] : Empty;
            if (merge.Settings.swatches)
            {
                float x = left+step*i - (p < Empty && i <= shifted ? slide*step : 0);
                GUI.color = new Color(1,1,1,i == 0 ? 1-slide : 1);
                GUI.DrawTexture(new Rect(x,y,size,size),balls[p]);
                GUI.color = Color.white;
            }
            if (p >= Empty || !merge.Settings.edges) continue;
            float w = Screen.width * (0.048f + (p == 0 || p == 4 ? pulse*0.07f : 0) +
                (p == 2 && merge.Gripping ? 0.11f : 0) + (p == 1 ? 0.016f*Mathf.Sin(Time.time*2) : 0));
            float h = Screen.height / (float)merge.Order.Count;
            if (p == (int)MergeProperty.Respiration) w *= 1+Mathf.PingPong(merge.Motion.Breath*0.5f,1);
            if (p == (int)MergeProperty.Expansion) w *= merge.Motion.Size;
            GUI.DrawTexture(new Rect(0,h*i,w,h),edges[p]);
            GUI.DrawTextureWithTexCoords(new Rect(Screen.width-w,h*i,w,h),edges[p],new Rect(1,0,-1,1));
        }
        float fade = (Time.time-removed)*2.5f;
        if (merge.Settings.swatches && fade < 1)
        {
            GUI.color = new Color(1,1,1,1-fade);
            for (int i = 0; i < 8; i++)
            {
                float x = left+step*(merge.Settings.capacity-1+fade)+fade*size*Mathf.Sin(i*17);
                GUI.DrawTextureWithTexCoords(new Rect(x,y+size*(i/8f+fade*Mathf.Cos(i*8)),size,size/8),
                    balls[lost],new Rect(0,1-(i+1)/8f,1,0.125f));
            }
        }
        GUI.color = before;
    }

    void OnDestroy()
    {
        foreach (var t in balls) Destroy(t);
        foreach (var t in edges) Destroy(t);
    }
}
