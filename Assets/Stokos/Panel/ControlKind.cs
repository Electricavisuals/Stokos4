namespace Stokos.Panel
{
    /// <summary>Kind of physical control on the panel (how it is touched and drawn).</summary>
    public enum ControlKind
    {
        Bang,
        Fader,
        Knob,
        /// <summary>Two-position slide switch.</summary>
        Switch2,
        /// <summary>Three-position slide switch (has a centre position).</summary>
        Switch3,
        /// <summary>12-position rotary switch ("galeta").</summary>
        Rotary,
        Toggle,
    }

    /// <summary>
    /// Physical function of a control, taken from the panel layout and the annotated photos
    /// of the real Stokos-4 (see Docs/control-map.md). It says what the control is, not how
    /// the sound engine maps it.
    /// </summary>
    public enum ControlRole
    {
        /// <summary>No known function (e.g. SWITCH_001).</summary>
        Unassigned,
        /// <summary>BANG: restart the sequence / re-randomise.</summary>
        Reset,
        /// <summary>Probability weight of one of the 10 frequency bands (roleIndex = band 0..9).</summary>
        BandWeight,
        /// <summary>Centre pitch of the module's frequency range.</summary>
        RangeCenter,
        /// <summary>Width of the module's frequency range ("pitch modulation amount").</summary>
        RangeWidth,
        /// <summary>12-position time preset ("galeta").</summary>
        TimePreset,
        /// <summary>Module clock speed (sequence speed).</summary>
        ClockSpeed,
        /// <summary>Note length / amplitude envelope time (provisional, not in the old patch).</summary>
        NoteTime,
        /// <summary>Waveform selector (provisional, not in the old patch).</summary>
        Waveform,
        /// <summary>Clock range: slow / fast.</summary>
        ClockMultiplier,
        /// <summary>Module follows module 1's clock (provisional).</summary>
        FollowModule1,
        /// <summary>Module on/off (top strip).</summary>
        Mute,
        /// <summary>UI only: panel skin, 0 = photo, 1 = clean photo, 2 = vector, 3 = line (multi-tap cycle).</summary>
        Skin,
        /// <summary>UI only: show the help overlay.</summary>
        Help,
        /// <summary>UI only: open the configuration page (outputs, reverb).</summary>
        Config,
        /// <summary>UI only: open the preset menu (factory and user presets, see PanelPresets).</summary>
        Presets,
    }
}
