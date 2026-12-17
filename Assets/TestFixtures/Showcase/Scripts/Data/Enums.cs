namespace Lanternfall
{
    /// <summary>How rare an item is; drives its name colour and drop weight.</summary>
    public enum Rarity
    {
        Common,
        Uncommon,
        Rare,
        Relic,
    }

    /// <summary>Kinds of damage enemies can resist.</summary>
    public enum DamageType
    {
        Slash,
        Blunt,
        Fire,
        Shadow,
    }

    /// <summary>The difficulty chosen in the main menu.</summary>
    public enum Difficulty
    {
        Story,
        Normal,
        Nightmare,
    }
}
