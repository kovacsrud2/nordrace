using UnityEngine;
using UnityEngine.InputSystem;
using Nordschleife;

/// <summary>Önálló, játékba belépve elinduló Nordrace játékmenet.</summary>
public class NordraceGame : MonoBehaviour
{
    enum State { Profile, Racing, Finished }
    State state = State.Profile;
    string playerName = "";
    string notice = "";
    TrackData track;
    Vector3[] centers;
    float[] cumulative;
    float[] halfWidths;
    int segment;
    float routeDistance, lateralOffset, headingYaw;
    float speed, elapsed, best = -1;
    bool timerStarted;
    int completedLaps;
    GameObject car, cameraRig;
    Material roadMat;
    GUIStyle title, body, button, field, hud;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { if (FindObjectOfType<NordraceGame>() == null) new GameObject("Nordrace runtime").AddComponent<NordraceGame>(); }

    void Start()
    {
        var asset = Resources.Load<TextAsset>("nordschleife_track");
        if (asset == null) { Debug.LogError("Nordschleife pályaadat nem található a Resources mappában."); return; }
        track = JsonUtility.FromJson<TrackData>(asset.text);
        centers = new Vector3[track.count]; cumulative = new float[track.count + 1]; halfWidths = new float[track.count];
        float minY = float.MaxValue;
        for (int i=0;i<track.count;i++) { int o=i*track.stride; centers[i]=new Vector3(track.points[o],track.points[o+2],track.points[o+1]); halfWidths[i]=track.points[o+3]*0.5f; minY=Mathf.Min(minY,centers[i].y); }
        for (int i=0;i<centers.Length;i++) centers[i].y-=minY;
        for(int i=0;i<centers.Length;i++) cumulative[i+1]=cumulative[i]+Vector3.Distance(centers[i],centers[(i+1)%centers.Length]);
        roadMat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")); roadMat.color=new Color(.19f,.2f,.2f);
        var builder = new GameObject("Nordschleife · 20.75 km").AddComponent<TrackBuilder>();
        builder.trackJson=asset; builder.roadMaterial=roadMat; builder.widthScale=1; builder.verticalScale=1; builder.chunkPoints=40; builder.Build();
        RenderSettings.ambientLight=new Color(.58f,.62f,.67f);
        var light=new GameObject("Alpesi délutáni nap").AddComponent<Light>(); light.type=LightType.Directional; light.intensity=1.15f; light.transform.rotation=Quaternion.Euler(48,-35,0);
        BuildScenery(); BuildCar();
    }
    void BuildScenery()
    {
        var grass=Mat(new Color(.22f,.34f,.21f)); var sky=Mat(new Color(.34f,.48f,.60f));
        var ground=GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name="Eifel-erdő talaja"; ground.transform.position=new Vector3(0,-3,0); ground.transform.localScale=new Vector3(2400,1,2400); ground.GetComponent<Renderer>().material=grass;
        // Fiktív pályaszéli táblák: semmilyen valós márkát nem használnak.
        for(int i=0;i<track.count;i+=95) { Vector3 p=centers[i]; Vector3 t=(centers[(i+2)%track.count]-centers[(i+track.count-2)%track.count]).normalized; Vector3 side=Vector3.Cross(t,Vector3.up).normalized; if(i%190==0) MakeSign(p+side*9,t,sky); }
        BuildRunoff();
        var trees=Mat(new Color(.10f,.20f,.12f));
        for(int i=0;i<track.count;i+=38) { Vector3 p=centers[i]; Vector3 t=(centers[(i+1)%track.count]-centers[(i+track.count-1)%track.count]).normalized; Vector3 side=Vector3.Cross(t,Vector3.up).normalized;
            for(int s=-1;s<=1;s+=2){ var tr=GameObject.CreatePrimitive(PrimitiveType.Capsule); tr.name="Eifel-fenyő"; tr.transform.position=p+side*(22+s*UnityEngine.Random.Range(0,12))+Vector3.up*4; tr.transform.localScale=new Vector3(2.6f,8,2.6f); tr.GetComponent<Renderer>().material=trees; Object.Destroy(tr.GetComponent<Collider>()); } }
    }
    Material Mat(Color c){var m=new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));m.color=c;return m;}
    void MakeSign(Vector3 p,Vector3 forward,Material m){var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Fiktív hirdetőtábla · NORDRACE";go.transform.position=p+Vector3.up*2;go.transform.rotation=Quaternion.LookRotation(forward);go.transform.localScale=new Vector3(4.5f,1.6f,.18f);go.GetComponent<Renderer>().material=m;var pole=GameObject.CreatePrimitive(PrimitiveType.Cylinder);pole.transform.position=p+Vector3.up*.75f;pole.transform.localScale=new Vector3(.12f,1.5f,.12f);pole.GetComponent<Renderer>().material=Mat(new Color(.22f,.23f,.23f));Object.Destroy(pole.GetComponent<Collider>());Object.Destroy(go.GetComponent<Collider>());}
    void BuildCar(){car=new GameObject("NR-01 · rally");var red=Mat(new Color(.78f,.12f,.055f));var dark=Mat(new Color(.055f,.065f,.07f));var glass=Mat(new Color(.12f,.22f,.26f));
        Part(PrimitiveType.Cube,new Vector3(0,.75f,0),new Vector3(1.9f,.65f,4.1f),red);Part(PrimitiveType.Cube,new Vector3(0,1.28f,.05f),new Vector3(1.5f,.72f,1.9f),glass);Part(PrimitiveType.Cube,new Vector3(0,1.55f,-1.75f),new Vector3(2.1f,.12f,.45f),dark);
        for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2){var w=GameObject.CreatePrimitive(PrimitiveType.Cylinder);w.name="Rally kerék";w.transform.SetParent(car.transform);w.transform.localPosition=new Vector3(x*1.02f,.42f,z*1.35f);w.transform.localRotation=Quaternion.Euler(0,0,90);w.transform.localScale=new Vector3(.78f,.32f,.78f);w.GetComponent<Renderer>().material=dark;}
        cameraRig=new GameObject("Külső követő kamera");var cam=cameraRig.AddComponent<Camera>();cam.fieldOfView=67;cam.nearClipPlane=.1f;cameraRig.AddComponent<AudioListener>();
    }
    void Part(PrimitiveType type,Vector3 pos,Vector3 scale,Material mat){var p=GameObject.CreatePrimitive(type);p.transform.SetParent(car.transform);p.transform.localPosition=pos;p.transform.localScale=scale;p.GetComponent<Renderer>().material=mat;Object.Destroy(p.GetComponent<Collider>());}
    void Update()
    {
        if(state!=State.Racing||track==null)return;
        var keyboard = Keyboard.current;
        float throttle=keyboard != null && keyboard.qKey.isPressed?1:0;
        float brake=keyboard != null && keyboard.aKey.isPressed?1:0;
        float steer=(keyboard != null && keyboard.mKey.isPressed?1:0)-(keyboard != null && keyboard.nKey.isPressed?1:0);
        float dt=Time.deltaTime;

        // Speed is in m/s. 3.3 m/s² gives a realistic 0–200 km/h run of about 17 seconds.
        int nearest = FindNearestSegment(car.transform.position);
        segment = nearest;
        float roadEdge = halfWidths[segment];
        float offRoadAmount = Mathf.Max(0f, Mathf.Abs(lateralOffset) - roadEdge);
        bool offRoad = offRoadAmount > 0.15f;
        float speedLimit = offRoad ? 18f : 250f / 3.6f;
        float acceleration = offRoad ? 1.2f : 3.3f;
        float deceleration = offRoad ? 18f : 9f;
        if (offRoad && speed > speedLimit)
            speed = Mathf.MoveTowards(speed, speedLimit, 7f * dt);
        else
            speed = Mathf.MoveTowards(speed, throttle > 0 ? speedLimit : 0f,
                (throttle > 0 ? acceleration : 1.2f) * dt);
        if (brake > 0f) speed = Mathf.MoveTowards(speed, 0f, deceleration * dt);
        // Gravel and grass strongly resist the car; exiting the road does not preserve racing speed.

        // Lower yaw rate makes each digital key press gentler; at speed, the steering gets progressively less effective.
        float turnRate = Mathf.Lerp(28f, 6f, Mathf.Clamp01(speed / (250f / 3.6f)));
        headingYaw += steer * turnRate * dt;
        car.transform.rotation = Quaternion.Euler(0f, headingYaw, 0f);
        car.transform.position += car.transform.forward * (speed * dt);

        // Project the freely moving car onto the closest nearby centerline segment.
        segment = FindNearestSegment(car.transform.position);
        Vector3 center = ClosestCenterPoint(car.transform.position, segment, out float along);
        Vector3 tangent = (centers[(segment + 1) % track.count] - centers[segment]).normalized;
        Vector3 right = new Vector3(tangent.z, 0f, -tangent.x);
        lateralOffset = Vector3.Dot(car.transform.position - center, right);
        car.transform.position = new Vector3(car.transform.position.x, center.y + .15f, car.transform.position.z);
        routeDistance = cumulative[segment] + along * (cumulative[segment + 1] - cumulative[segment]);
        float trackLength = cumulative[track.count];
        routeDistance += Mathf.Round((previousRouteDistance - routeDistance) / trackLength) * trackLength;
        previousRouteDistance = routeDistance;

        int lapIndex = Mathf.FloorToInt(routeDistance / trackLength);
        if (!timerStarted && lapIndex >= 1)
        {
            timerStarted = true;
            completedLaps = lapIndex;
            elapsed = 0f;
        }
        else if (timerStarted)
        {
            if (lapIndex > completedLaps)
            {
                if (best < 0f || elapsed < best) best = elapsed;
                completedLaps = lapIndex;
                elapsed = 0f;
            }
            else elapsed += dt;
        }
        Vector3 cp=car.transform.position-car.transform.forward*8+Vector3.up*4.2f;
        cameraRig.transform.position=Vector3.Lerp(cameraRig.transform.position,cp,dt*5);
        cameraRig.transform.rotation=Quaternion.Slerp(cameraRig.transform.rotation,Quaternion.LookRotation(car.transform.position+Vector3.up-cameraRig.transform.position),dt*5);
    }
    float previousRouteDistance;

    int FindNearestSegment(Vector3 position)
    {
        int bestIndex = segment;
        float bestDistance = float.MaxValue;
        // Search locally around the previous centerline position (the line has 5 m samples).
        for (int offset = -45; offset <= 45; offset++)
        {
            int i = (segment + offset + track.count) % track.count;
            int next = (i + 1) % track.count;
            Vector3 point = ClosestCenterPoint(position, i, out _);
            float d = (point - position).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; bestIndex = i; }
        }
        return bestIndex;
    }

    Vector3 ClosestCenterPoint(Vector3 position, int i, out float along)
    {
        int next = (i + 1) % track.count;
        Vector3 a = centers[i], b = centers[next];
        Vector3 flatPosition = new Vector3(position.x, a.y, position.z);
        Vector3 flatA = new Vector3(a.x, a.y, a.z), flatB = new Vector3(b.x, a.y, b.z);
        Vector3 delta = flatB - flatA;
        along = delta.sqrMagnitude > .001f ? Mathf.Clamp01(Vector3.Dot(flatPosition - flatA, delta) / delta.sqrMagnitude) : 0f;
        return Vector3.Lerp(a, b, along);
    }

    void BuildRunoff()
    {
        // Textured-free gravel strips on both sides make the usable runoff zone visible.
        var gravel = Mat(new Color(.38f,.36f,.31f));
        var root = new GameObject("Gravel runoff · 12 m each side");
        for (int sideSign = -1; sideSign <= 1; sideSign += 2)
        {
            var vertices = new Vector3[track.count * 2];
            var triangles = new int[track.count * 6];
            for (int i=0; i<track.count; i++)
            {
                Vector3 tangent = (centers[(i+1)%track.count] - centers[(i+track.count-1)%track.count]).normalized;
                Vector3 right = new Vector3(tangent.z,0f,-tangent.x) * sideSign;
                vertices[i*2] = centers[i] + right * (halfWidths[i] + .2f);
                vertices[i*2+1] = centers[i] + right * (halfWidths[i] + 12f);
                int next = (i+1)%track.count, t=i*6;
                if (sideSign > 0)
                {
                    triangles[t]=i*2; triangles[t+1]=next*2; triangles[t+2]=i*2+1;
                    triangles[t+3]=i*2+1; triangles[t+4]=next*2; triangles[t+5]=next*2+1;
                }
                else
                {
                    triangles[t]=i*2; triangles[t+1]=i*2+1; triangles[t+2]=next*2;
                    triangles[t+3]=i*2+1; triangles[t+4]=next*2+1; triangles[t+5]=next*2;
                }
            }
            var mesh = new Mesh { name = "Gravel runoff mesh" };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices=vertices; mesh.triangles=triangles; mesh.RecalculateNormals();
            var strip = new GameObject(sideSign < 0 ? "Left gravel shoulder" : "Right gravel shoulder");
            strip.transform.SetParent(root.transform,false);
            strip.AddComponent<MeshFilter>().sharedMesh=mesh;
            strip.AddComponent<MeshRenderer>().sharedMaterial=gravel;
        }
    }
    int FindSegment(float distance)
    {
        float length = cumulative[track.count];
        float d = Mathf.Repeat(distance, length);
        int low = 0, high = track.count;
        while (high - low > 1)
        {
            int mid = (low + high) / 2;
            if (cumulative[mid] <= d) low = mid; else high = mid;
        }
        return Mathf.Min(low, track.count - 1);
    }

    Vector3 SampleTrack(float distance)
    {
        float length = cumulative[track.count];
        float d = Mathf.Repeat(distance, length);
        int i = FindSegment(d), next = (i + 1) % track.count;
        float span = cumulative[i + 1] - cumulative[i];
        float t = span > 0.001f ? (d - cumulative[i]) / span : 0f;
        return Vector3.Lerp(centers[i], centers[next], t);
    }

    void OnGUI(){if(title==null){title=new GUIStyle(GUI.skin.label){fontSize=42,fontStyle=FontStyle.Bold,normal={textColor=Color.white}};body=new GUIStyle(GUI.skin.label){fontSize=18,normal={textColor=new Color(.78f,.83f,.85f)}};button=new GUIStyle(GUI.skin.button){fontSize=19,fontStyle=FontStyle.Bold};field=new GUIStyle(GUI.skin.textField){fontSize=22};hud=new GUIStyle(GUI.skin.label){fontSize=24,fontStyle=FontStyle.Bold,normal={textColor=Color.white}};}
        if(state==State.Profile){GUI.Box(new Rect(0,0,Screen.width,Screen.height),"");GUI.Label(new Rect(70,60,500,70),"NORDRACE",title);GUI.Label(new Rect(74,135,600,36),"Nürburgring Nordschleife · időfutam",body);GUI.Label(new Rect(74,235,240,32),"Versenyző neve",body);playerName=GUI.TextField(new Rect(74,273,350,48),playerName,field);GUI.Label(new Rect(74,344,650,80),"Q gyorsítás     A fékezés\nN balra       M jobbra",body);if(GUI.Button(new Rect(74,450,250,58),"PÁLYÁRA ÁLL",button)&&!string.IsNullOrWhiteSpace(playerName)){state=State.Racing;routeDistance=Mathf.Max(0,cumulative[track.count]-300f);segment=FindSegment(routeDistance);lateralOffset=0;speed=0;elapsed=0;timerStarted=false;completedLaps=0;previousRouteDistance=routeDistance;car.transform.position=SampleTrack(routeDistance);headingYaw=Quaternion.LookRotation((centers[(segment+1)%track.count]-centers[segment]).normalized).eulerAngles.y;car.transform.rotation=Quaternion.Euler(0,headingYaw,0);}GUI.Label(new Rect(74,550,700,35),"20,75 km · 73 kanyar · fiktív NORDRACE szponzoráció",body);}
        else {GUI.Box(new Rect(20,20,320,118),"");GUI.Label(new Rect(38,32,300,35),playerName+"  ·  NR-01",body);GUI.Label(new Rect(38,68,290,42),timerStarted?"KÖR "+completedLaps+"  "+TimeText(elapsed):"KIGYORSÍTÁS",hud);if(best>=0)GUI.Label(new Rect(38,103,290,30),"Legjobb: "+TimeText(best),body);GUI.Label(new Rect(Screen.width-220,30,200,45),$"{speed*3.6f:000} km/h",hud);if(state==State.Finished){GUI.Box(new Rect(Screen.width/2-210,Screen.height/2-100,420,200),"");GUI.Label(new Rect(Screen.width/2-160,Screen.height/2-75,340,40),"CÉLBA ÉRTÉL!",title);GUI.Label(new Rect(Screen.width/2-150,Screen.height/2-20,300,40),"Idő: "+TimeText(elapsed),body);if(GUI.Button(new Rect(Screen.width/2-90,Screen.height/2+40,180,45),"ÚJRA",button)){elapsed=0;timerStarted=false;completedLaps=0;routeDistance=Mathf.Max(0,cumulative[track.count]-300f);segment=FindSegment(routeDistance);lateralOffset=0;speed=0;state=State.Racing;previousRouteDistance=routeDistance;car.transform.position=SampleTrack(routeDistance);headingYaw=Quaternion.LookRotation((centers[(segment+1)%track.count]-centers[segment]).normalized).eulerAngles.y;car.transform.rotation=Quaternion.Euler(0,headingYaw,0);}}}
    }
    string TimeText(float t){int min=(int)(t/60);return $"{min:00}:{t%60:00.000}";}
}
