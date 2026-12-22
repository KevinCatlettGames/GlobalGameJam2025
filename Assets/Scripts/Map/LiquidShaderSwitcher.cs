using UnityEngine;
using UnityEngine.Rendering;

public class LiquidShaderSwitcher : MonoBehaviour
{
    [SerializeField] int matIndex = 0;
    public void SwitchToOrtho()
    {
#if UNITY_SWITCH || UNITY_STANDALONE_LINUX
        return;
#endif
        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        Material[] m = meshRenderer?.materials;
        if (m != null)
            m[matIndex].SetFloat("_isOrtho", 1);
    }
}