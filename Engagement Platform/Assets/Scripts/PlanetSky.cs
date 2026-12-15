using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Places the background planets (Venus, Mars, Jupiter, Saturn) on the sky. Only an editor tool: right-click the
/// component → Place Planets. At runtime the SkyAnchor on the same object keeps them at a fixed direction and size,
/// like the sun.
///
/// Realism rules it follows:
/// - All planets lie on the ecliptic. The Moon's orbit is only ~5 degrees off it, so the great circle through the
///   sun and the Moon is used as the ecliptic. Position is given in degrees along that circle (0 = sun, positive =
///   towards the Moon) and a small angle above or below it.
/// - Venus is never more than 47 degrees from the sun.
/// - Each planet is lit from its own phase angle (see SH_Planet): outer planets are almost fully lit, Venus near the
///   sun is a crescent.
/// Sizes are deliberately larger than real (real Jupiter is ~0.013 degrees, less than one pixel in a Quest) so they
/// read as planets, but they stay well below the sun.
/// </summary>
public class PlanetSky : MonoBehaviour
{
    [Serializable]
    public class Planet
    {
        public string name = "Planet";
        public Transform body;
        [Tooltip("Optional rings (Saturn). A quad, placed at the body's position.")]
        public Transform rings;
        [Tooltip("Optional glow quad (like MoonGlow), placed at the body's centre and turned to the ship. The ball hides " +
                 "its middle, so only a soft halo around the edge shows.")]
        public Transform glow;
        [Tooltip("Glow width as a multiple of the ball's diameter.")]
        public float glowSize = 3f;
        [Tooltip("Degrees along the ecliptic from the sun. Positive = towards the Moon.")]
        public float alongEcliptic;
        [Tooltip("Degrees above (+) or below (-) the ecliptic. Real planets stay within a few degrees.")]
        public float aboveEcliptic;
        [Tooltip("Apparent diameter of the ball in degrees.")]
        public float angularSize = 0.3f;
        [Tooltip("Apparent outer diameter of the rings in degrees.")]
        public float ringAngularSize;
        [Tooltip("Sun-planet-viewer angle. 0 = fully lit, 90 = half lit, 150 = thin crescent.")]
        [Range(0f, 170f)] public float phaseAngle = 10f;
    }

    [Tooltip("The ship. The planets are placed around its current position.")]
    [SerializeField] private Transform viewpoint;
    [Tooltip("The sun (the object with the SkyAnchor).")]
    [SerializeField] private Transform sun;
    [Tooltip("The Moon at the end of the route.")]
    [SerializeField] private Transform moon;
    [Tooltip("Distance from the ship, about the sun's distance (~4400). Keep it under ~5000: with the near clip plane at " +
             "0.01 the depth buffer can no longer tell objects beyond ~5800 from the far plane, and the skybox then draws " +
             "over them (black disc). Size on the sky does not depend on this, it is computed from Angular Size.")]
    [SerializeField] private float distance = 4500f;
    [Tooltip("How far the rings are tilted towards the viewer, in degrees. 0 = edge-on.")]
    [SerializeField] private float ringOpening = 22f;
    [Tooltip("Roll of the rings around the view direction, in degrees.")]
    [SerializeField] private float ringRoll = -18f;
    [SerializeField] private List<Planet> planets = new List<Planet>();

#if UNITY_EDITOR
    [ContextMenu("Place Planets")]
    private void PlacePlanets()
    {
        if (viewpoint == null || sun == null || moon == null)
        {
            Debug.LogWarning("PlanetSky: assign viewpoint, sun and moon first.", this);
            return;
        }

        Vector3 origin = viewpoint.position;
        Vector3 sunDir = (sun.position - origin).normalized;
        Vector3 moonDir = (moon.position - origin).normalized;
        Vector3 pole = Vector3.Cross(sunDir, moonDir).normalized;

        Undo.RecordObject(transform, "Place Planets");
        transform.position = origin;

        foreach (Planet p in planets)
        {
            if (p.body == null) continue;

            Vector3 dir = Quaternion.AngleAxis(p.alongEcliptic, pole) * sunDir;
            float above = p.aboveEcliptic * Mathf.Deg2Rad;
            dir = (dir * Mathf.Cos(above) + pole * Mathf.Sin(above)).normalized;
            Vector3 position = origin + dir * distance;

            Undo.RecordObject(p.body, "Place Planets");
            p.body.position = position;
            p.body.localScale = Vector3.one * Diameter(p.angularSize);

            // Light comes from the viewer's side, turned towards the sun by the phase angle.
            Vector3 toViewer = -dir;
            Vector3 axis = Vector3.Cross(toViewer, sunDir);
            Vector3 lightDir = axis.sqrMagnitude > 1e-8f
                ? Quaternion.AngleAxis(p.phaseAngle, axis.normalized) * toViewer
                : toViewer;
            Renderer r = p.body.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null)
            {
                Undo.RecordObject(r.sharedMaterial, "Place Planets");
                r.sharedMaterial.SetVector("_LightDir", lightDir);
                EditorUtility.SetDirty(r.sharedMaterial);
            }

            if (p.rings != null)
            {
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, toViewer).normalized;
                float open = ringOpening * Mathf.Deg2Rad;
                Vector3 ringNormal = up * Mathf.Cos(open) + toViewer * Mathf.Sin(open);
                ringNormal = Quaternion.AngleAxis(ringRoll, toViewer) * ringNormal;

                Undo.RecordObject(p.rings, "Place Planets");
                p.rings.position = position;
                // The quad lies in its local XY plane, so its local Z is the ring's normal.
                p.rings.rotation = Quaternion.LookRotation(ringNormal, toViewer);
                float ringDiameter = Diameter(p.ringAngularSize);
                p.rings.localScale = new Vector3(ringDiameter, ringDiameter, 1f);
            }

            if (p.glow != null)
            {
                Undo.RecordObject(p.glow, "Place Planets");
                // Shift the glow towards the lit side, so a crescent (Venus) glows around the crescent and not
                // around its dark night side. Almost no shift for the nearly fully lit outer planets.
                Vector3 litSide = Vector3.ProjectOnPlane(lightDir, dir).normalized;
                float radius = Diameter(p.angularSize) * 0.5f;
                // Just behind the ball (seen from the ship), so the ball always hides the glow's middle, also when
                // looked at from another angle (Scene view).
                p.glow.position = position + dir * radius * 1.05f + litSide * radius * (p.phaseAngle / 180f);
                // A quad's visible side faces its local -Z, so +Z points away from the ship.
                p.glow.rotation = Quaternion.LookRotation(dir, Vector3.up);
                p.glow.localScale = Vector3.one * Diameter(p.angularSize) * p.glowSize;
            }

            Debug.Log($"PlanetSky: {p.name} at {Vector3.Angle(dir, sunDir):0}° from the sun, " +
                      $"{Vector3.Angle(dir, moonDir):0}° from the Moon, {p.body.localScale.x:0.0} units wide.", this);
        }
    }

    private float Diameter(float degrees) => 2f * distance * Mathf.Tan(degrees * 0.5f * Mathf.Deg2Rad);
#endif
}
