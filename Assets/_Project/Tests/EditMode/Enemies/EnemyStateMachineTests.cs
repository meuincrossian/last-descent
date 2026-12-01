using LastDescent.Enemies;
using NUnit.Framework;
using UnityEngine;

namespace LastDescent.Tests.Enemies
{
    public class EnemyStateMachineTests
    {
        private sealed class FakeEnemy : IEnemyContext
        {
            public bool IsAlive { get; set; } = true;
            public bool IsStunned { get; set; }
            public bool HasTarget { get; set; }
            public bool HasGoal { get; set; }
            public bool TargetInAttackRange { get; set; }
            public bool AttackReady { get; set; } = true;
            public float Windup { get; set; } = 0.5f;
            public float Recover { get; set; } = 0.3f;
            public float DeathDuration { get; set; } = 1f;

            public int Strikes, Deaths, Despawns, Staggers, Windups, AttackEnds;
            public string LastMove = "";

            public bool RefreshTarget() => HasTarget;
            public void MoveToTarget() => LastMove = "target";
            public void MoveToGoal() => LastMove = "goal";
            public void StopMoving() => LastMove = "stop";
            public void FaceTarget() { }
            public void BeginWindup() => Windups++;
            public void Strike() { Strikes++; AttackReady = false; }
            public void EndAttack() => AttackEnds++;
            public void Stagger() => Staggers++;
            public void OnDied() => Deaths++;
            public void Despawn() => Despawns++;
        }

        private FakeEnemy _enemy;
        private EnemyStateMachine _fsm;

        [SetUp]
        public void SetUp()
        {
            _enemy = new FakeEnemy();
            _fsm = new EnemyStateMachine(_enemy);
        }

        [Test]
        public void StartsIdle_StaysIdleWithoutTargetOrGoal()
        {
            _fsm.Tick(0.1f);
            Assert.IsInstanceOf<IdleState>(_fsm.Current);
        }

        [Test]
        public void Idle_ToChase_WhenTargetAppears()
        {
            _enemy.HasTarget = true;
            _fsm.Tick(0.1f);
            Assert.IsInstanceOf<ChaseState>(_fsm.Current);
            _fsm.Tick(0.1f);
            Assert.AreEqual("target", _enemy.LastMove);
        }

        [Test]
        public void Chase_WalksToGoal_WithoutTarget()
        {
            _enemy.HasGoal = true;
            _fsm.Tick(0.1f);
            _fsm.Tick(0.1f);
            Assert.IsInstanceOf<ChaseState>(_fsm.Current);
            Assert.AreEqual("goal", _enemy.LastMove);
        }

        [Test]
        public void Attack_WindupStrikeRecover_ThenChase()
        {
            _enemy.HasTarget = true;
            _fsm.Tick(0.1f);             // -> chase
            _enemy.TargetInAttackRange = true;
            _fsm.Tick(0.1f);             // -> attack
            Assert.IsInstanceOf<AttackState>(_fsm.Current);
            Assert.AreEqual(1, _enemy.Windups);

            _fsm.Tick(0.3f);
            Assert.AreEqual(0, _enemy.Strikes, "still winding up");
            _fsm.Tick(0.25f);
            Assert.AreEqual(1, _enemy.Strikes);
            Assert.AreEqual(AttackPhase.Recover, _fsm.Attack.Phase);

            _fsm.Tick(0.31f);
            Assert.IsInstanceOf<ChaseState>(_fsm.Current);
            Assert.AreEqual(1, _enemy.AttackEnds);
        }

        [Test]
        public void Chase_InRangeButOnCooldown_HoldsPosition()
        {
            _enemy.HasTarget = true;
            _enemy.TargetInAttackRange = true;
            _enemy.AttackReady = false;
            _fsm.Tick(0.1f);
            _fsm.Tick(0.1f);
            Assert.IsInstanceOf<ChaseState>(_fsm.Current);
            Assert.AreEqual("stop", _enemy.LastMove);
        }

        [Test]
        public void Stun_InterruptsAttack_ThenReturnsToChase()
        {
            _enemy.HasTarget = true;
            _enemy.TargetInAttackRange = true;
            _fsm.Tick(0.1f);
            _fsm.Tick(0.1f);
            Assert.IsInstanceOf<AttackState>(_fsm.Current);

            _fsm.Stun(0.4f);
            Assert.IsInstanceOf<StunnedState>(_fsm.Current);
            Assert.AreEqual(1, _enemy.AttackEnds, "telegraph cleared on interrupt");
            Assert.AreEqual(1, _enemy.Staggers);
            _fsm.Tick(0.3f);
            Assert.IsInstanceOf<StunnedState>(_fsm.Current);
            _fsm.Tick(0.2f);
            Assert.IsInstanceOf<ChaseState>(_fsm.Current);
        }

        [Test]
        public void StatusStun_KeepsEnemyStunnedUntilItEnds()
        {
            _enemy.IsStunned = true;
            _fsm.Tick(1f);
            Assert.IsInstanceOf<StunnedState>(_fsm.Current);
            _fsm.Tick(5f);
            Assert.IsInstanceOf<StunnedState>(_fsm.Current);
            _enemy.IsStunned = false;
            _fsm.Tick(0.1f);
            Assert.IsInstanceOf<ChaseState>(_fsm.Current);
        }

        [Test]
        public void Death_FromAnyState_GrantsOnceAndDespawnsAfterDuration()
        {
            _enemy.HasTarget = true;
            _fsm.Tick(0.1f);
            _enemy.IsAlive = false;
            _fsm.Tick(0.1f);
            Assert.IsInstanceOf<DeadState>(_fsm.Current);
            Assert.AreEqual(1, _enemy.Deaths);

            _fsm.Stun(1f);
            Assert.IsInstanceOf<DeadState>(_fsm.Current, "dead enemies cannot be stunned");
            _fsm.Tick(0.5f);
            Assert.AreEqual(0, _enemy.Despawns);
            _fsm.Tick(0.6f);
            _fsm.Tick(0.6f);
            Assert.AreEqual(1, _enemy.Despawns);
            Assert.AreEqual(1, _enemy.Deaths);
        }

        [Test]
        public void AnimNames_MatchPackStates()
        {
            Assert.AreEqual("Move_Left", EnemyAnimNames.State(EnemyAnim.Move, EnemyAnimNames.Facing(new Vector2(-1f, 0.2f))));
            Assert.AreEqual("Attack_Back", EnemyAnimNames.State(EnemyAnim.Attack, EnemyAnimNames.Facing(Vector2.up)));
            Assert.AreEqual("Idle_Front", EnemyAnimNames.State(EnemyAnim.Idle, EnemyAnimNames.Facing(Vector2.zero)));
        }
    }
}
