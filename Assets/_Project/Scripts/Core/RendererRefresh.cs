using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HunterAwakening
{
    /// <summary>
    /// Works around the GPU Resident Drawer keeping the previous area's meshes after a scene change: they went on
    /// being drawn, without materials (bright magenta), wherever the new area left the view open — a band along the
    /// exam swamp's horizon, Hometown's trees above the exam plaza. Restarting the drawer after each area loads
    /// rebuilds it from the scene actually loaded.
    /// </summary>
    static class RendererRefresh
    {
        static bool first = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            first = true;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (first) { first = false; return; } // the first scene starts with a fresh drawer
            if (GraphicsSettings.currentRenderPipeline is not IGPUResidentRenderPipeline pipeline
                || pipeline.gpuResidentDrawerMode == GPUResidentDrawerMode.Disabled) return;
            IGPUResidentRenderPipeline.ReinitializeGPUResidentDrawer();
        }
    }
}
