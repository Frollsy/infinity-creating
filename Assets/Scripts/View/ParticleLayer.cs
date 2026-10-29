namespace InfinityCreating.View
{
    /// <summary>Particle flavours the gameplay emits (names follow the original's systems).</summary>
    public enum ParticleKind
    {
        /// <summary><c>o_note_particlesystem.squares</c> — the little squares that pop off a chip.</summary>
        HitSquare,

        /// <summary><c>o_note_particlesystem.diamonds</c> — diamond dust, tinted by judgement.</summary>
        HitDiamond,

        /// <summary><c>o_combodisplay</c>'s particle system (<c>pt_diamonddust</c>) around the badge.</summary>
        ComboDust,
    }

    /// <summary>One emission request, in playfield space (320x180, y down).</summary>
    public struct ParticleBurst
    {
        public ParticleKind Kind;
        public float X;
        public float Y;
        public float VelocityX;
        public float VelocityY;
        public float LifeSeconds;
        public float Size;
        public int Judgement;      // 0..4, picks the tint
    }

    /// <summary>
    /// Seam for the particle systems (docs/ARCHITECTURE.md A5 pattern).
    ///
    /// The original spawns particles from three places: hit sparks (<c>handle_judgement_normal</c> →
    /// <c>spawn_square_note_particles</c> / <c>spawn_diamond_note_particles</c>), the combo badge
    /// (<c>o_combodisplay</c>), and CGMK's own <c>particle_system_add_particle</c> calls
    /// (<c>o_csm_particle_system</c> / <c>o_csm_sprite_drawer</c>) which gimmick charts drive directly.
    ///
    /// Keeping the seam here means the gmk milestone can add emissions without touching gameplay:
    /// it only needs an implementation of this interface plus the existing mod layer.
    /// </summary>
    public interface IParticleLayer
    {
        /// <summary>World-space particle pass; called once per rendered frame after the playfield.</summary>
        void Update(double nowMs);

        void Emit(in ParticleBurst burst);

        /// <summary>True when nothing is alive and the draw pass can be skipped.</summary>
        bool Active { get; }
    }

    /// <summary>No particles: the playfield renders exactly as before.</summary>
    public sealed class NullParticleLayer : IParticleLayer
    {
        public bool Active => false;
        public void Update(double nowMs) { }
        public void Emit(in ParticleBurst burst) { }
    }
}
