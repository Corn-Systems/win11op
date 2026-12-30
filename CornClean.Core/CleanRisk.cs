
namespace CornSystems.CornClean
{
    // Safe: caches that rebuild themselves. Moderate: safe to remove, but you lose something you
    // might want later (crash dumps for troubleshooting). Permanent: can't go through the holding
    // area, so it can't be undone (Recycle Bin, DISM component cleanup, Windows.old).
    public enum cleanRisk { safe, moderate, permanent }
}
