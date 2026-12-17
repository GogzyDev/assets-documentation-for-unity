---
name: Scripts
---
# Scripts

One assembly, `Lanternfall`, two folders:

- **Data**: ScriptableObject types designers create assets from.
- **Gameplay**: MonoBehaviours.

```csharp
// Everything that can be hurt goes through Health:
target.GetComponent<Health>().TakeDamage(weapon.Damage, weapon.DamageType);
```

Key types: [Health](type:Lanternfall.Health), [PlayerController](type:Lanternfall.PlayerController), [EnemyBrain](type:Lanternfall.EnemyBrain), [Interactable](type:Lanternfall.Interactable), [WaveSpawner](type:Lanternfall.WaveSpawner).
