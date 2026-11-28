using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SoldierBeeMovement : EnemyMovement
{
    /// <summary>Mantém distância e atira (RangedEnemyAttack).</summary>
    protected override bool IsRanged => true;
}
