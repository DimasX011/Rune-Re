using UnityEngine;
namespace NordicInteriorsV9
{
    public sealed class NordicInteriorLightV9 : MonoBehaviour
    {
        public Light source;
        public float amplitude=.16f;
        float initial,seed;
        void Awake(){if(source)initial=source.intensity;seed=transform.position.x*.67f+transform.position.z*.37f;}
        void Update(){if(source)source.intensity=initial*(1f+amplitude*(2f*Mathf.PerlinNoise(seed,Time.time*6f)-1f));}
        void OnDisable(){if(source)source.intensity=initial;}
    }
}
