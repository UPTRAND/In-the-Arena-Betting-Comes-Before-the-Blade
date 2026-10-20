#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using InTheArena.Unit;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnitType = InTheArena.Unit.Unit;

namespace InTheArena.Editor.Unit
{
    public sealed class SkillSystemTests
    {
        private readonly List<Object> m_Created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = m_Created.Count - 1; i >= 0; i--)
                if (m_Created[i] != null) Object.DestroyImmediate(m_Created[i]);
            m_Created.Clear();
            UnitRegistry.Clear();
        }

        [Test]
        public void CombatLogs_StatusLifecycleIncludesSourceTargetAndDuration()
        {
            UnitType owner = CreateUnit(0);
            UnitType target = CreateUnit(1);
            DebuffData data = CreateStatus<DebuffData>(new RootStatusBehavior(), 1.5f);

            List<string> logs = CaptureCombatLogs(() =>
            {
                StatusEffectRuntime effect = target.ApplyStatusEffect(data, owner);
                Assert.That(effect, Is.Not.Null);
                target.ApplyStatusEffect(data, owner);
                Assert.That(effect.Tick(1.5f), Is.False);
                target.RemoveStatusEffect(effect, true);
            });

            Assert.That(logs.Exists(log => log.Contains("팀 Red") && log.Contains("팀 Blue") &&
                log.Contains("상태효과 적용 (잔여 1.5초")), Is.True);
            Assert.That(logs.Exists(log => log.Contains("상태효과 갱신")), Is.True);
            Assert.That(logs.Exists(log => log.Contains("상태효과 만료")), Is.True);
            Assert.That(target.IsRooted, Is.False);
        }

        [Test]
        public void CombatLogs_CavalierReportsSpeedThenDefenseWithoutRepeating()
        {
            UnitType owner = CreateUnit(0);
            var guardBehavior = new StatRankStatusBehavior();
            SetField(guardBehavior, "m_Stat", UnitRankStat.Defense);
            BuffData guard = CreateStatus<BuffData>(guardBehavior, 5f);
            SetField(guard, "m_EffectName", "돌진 후 방어");
            var chargeBehavior = new ChargeSpeedStatusBehavior();
            SetField(chargeBehavior, "m_DefenseBuff", guard);
            BuffData charge = CreateStatus<BuffData>(chargeBehavior, 5f);
            SetField(charge, "m_EffectName", "돌진 속도");

            List<string> logs = CaptureCombatLogs(() =>
            {
                StatusEffectRuntime speed = owner.ApplyStatusEffect(charge, owner);
                Assert.That(speed.Tick(5f), Is.False);
                owner.RemoveStatusEffect(speed, true);
                StatusEffectRuntime defense = owner.FindActiveEffect(guard);
                Assert.That(defense, Is.Not.Null);
                Assert.That(defense.Tick(5f), Is.False);
                owner.RemoveStatusEffect(defense, true);
            });

            Assert.That(logs.Exists(log => log.Contains("이동속도 0단계 → +2단계")), Is.True);
            Assert.That(logs.Exists(log => log.Contains("방어력 0단계 → +1단계")), Is.True);
            Assert.That(logs.FindAll(log => log.Contains("[돌진 속도] 상태효과 적용")).Count, Is.EqualTo(1));
            Assert.That(owner.ActiveDataEffects, Is.Empty);
        }

        [Test]
        public void CombatLogs_SkillSuccessIsNotReportedForNoEffect()
        {
            UnitType owner = CreateUnit(0);
            SkillData data = CreateSkill(SkillType.Active, new SelfSkillTargeting(),
                SkillExecutionMode.EffectsOnly, null, 1f, new HealSkillEffect());
            SkillRuntime runtime = data.CreateRuntime(owner);
            var targets = new SkillTargetSet();
            targets.Add(owner);

            List<string> noEffectLogs = CaptureCombatLogs(() =>
                Assert.That(runtime.Execute(targets), Is.EqualTo(SkillExecutionResult.NoEffect)));
            Assert.That(noEffectLogs.Exists(log => log.Contains("스킬 실행 성공")), Is.False);

            runtime.Tick(data.FailureRetryDelay);
            SetField(owner, "m_CurrentHp", 50f);
            List<string> successLogs = CaptureCombatLogs(() =>
                Assert.That(runtime.Execute(targets), Is.EqualTo(SkillExecutionResult.Success)));
            Assert.That(successLogs.Exists(log => log.Contains("[Test] 스킬 실행 성공")), Is.True);
        }

        [Test]
        public void CombatLogs_ReviveReportsActualHpOnlyOnce()
        {
            UnitType owner = CreateUnit(0);
            SkillData data = CreateSkill(SkillType.Passive, new SelfSkillTargeting(),
                SkillExecutionMode.BehaviorOnly, new RetryReviveSkillBehavior(), 0f);
            SetField(owner.UnitData, "m_SkillDatas", new List<SkillData> { data });
            owner.Initialize(owner.UnitData, owner.Team);

            List<string> logs = CaptureCombatLogs(() =>
            {
                owner.ApplyDamage(1000f);
                Assert.That(owner.CurrentHp, Is.EqualTo(40f));
                owner.ApplyDamage(1000f);
                Assert.That(owner.IsDead, Is.True);
            });

            Assert.That(logs.FindAll(log => log.Contains("부활 회복 HP")).Count, Is.EqualTo(1));
            Assert.That(logs.Exists(log => log.Contains("40의 부활 회복 HP")), Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CombatLogs_KnightShieldReportsOnlyActualBlocks(bool hasAttacker)
        {
            UnitType owner = CreateUnit(0);
            UnitType attacker = hasAttacker ? CreateUnit(1) : null;
            UnitData knight = AssetDatabase.LoadAssetAtPath<UnitData>(
                "Assets/ScriptableObject/Unit/Unit_Base/UnitData_Knight.asset");
            Assert.That(knight, Is.Not.Null);
            Assert.That(knight.SkillDatas.Count, Is.EqualTo(1));
            SkillData shield = knight.SkillDatas[0];
            Assert.That(shield.Behavior, Is.TypeOf<IronDefenseSkillBehavior>());
            SetField(owner.UnitData, "m_SkillDatas", new List<SkillData> { shield });
            owner.Initialize(owner.UnitData, owner.Team);
            SkillRuntime runtime = owner.Skills[0];
            var damage = new DamageContext
            {
                Source = new UnitHandle(attacker),
                Target = owner,
                Amount = 25f,
                IgnoreDefense = true
            };

            List<string> logs = CaptureCombatLogs(() =>
            {
                owner.ApplyDamage(0f, attacker);
                Assert.That(runtime.CurrentCooldown, Is.Zero);
                Assert.That(owner.ApplyDamage(in damage), Is.Zero);
                Assert.That(owner.CurrentHp, Is.EqualTo(100f));
                Assert.That(runtime.CurrentCooldown, Is.EqualTo(shield.Cooldown));

                Assert.That(owner.ApplyDamage(in damage), Is.EqualTo(25f));
                runtime.Tick(shield.Cooldown);
                Assert.That(owner.ApplyDamage(in damage), Is.Zero);
                Assert.That(owner.CurrentHp, Is.EqualTo(75f));
            });

            List<string> blocks = logs.FindAll(log => log.Contains("철벽 방어 발동:"));
            Assert.That(blocks.Count, Is.EqualTo(2));
            Assert.That(blocks[0], Does.Contain($"[{shield.SkillName}]"));
            Assert.That(blocks[0], Does.Contain("피해 25 무효화"));
            Assert.That(blocks[0], Does.Contain("남은 쿨다운"));
            Assert.That(blocks[0], Does.Contain(hasAttacker ? "팀 Blue" : "대상 없음"));
        }

        private static List<string> CaptureCombatLogs(System.Action action)
        {
            var logs = new List<string>();
            Application.LogCallback callback = (message, stackTrace, type) =>
            {
                if (type == LogType.Log) logs.Add(message);
            };
            Application.logMessageReceived += callback;
            try { action(); }
            finally { Application.logMessageReceived -= callback; }
            return logs;
        }

        [Test]
        public void SkillRuntime_StateIsIsolatedPerUnit()
        {
            UnitType first = CreateUnit(0);
            UnitType second = CreateUnit(0);
            SkillData data = CreateSkill(
                SkillType.Passive,
                new SelfSkillTargeting(),
                SkillExecutionMode.BehaviorOnly,
                new LifeStealSkillBehavior(),
                4f);
            SetField(data, "m_Cooldown", 4f);

            SkillRuntime firstRuntime = data.CreateRuntime(first);
            SkillRuntime secondRuntime = data.CreateRuntime(second);
            firstRuntime.CommitPassiveSuccess();

            Assert.That(firstRuntime.CurrentCooldown, Is.EqualTo(4f));
            Assert.That(secondRuntime.CurrentCooldown, Is.Zero);
        }

        [Test]
        public void LowestHealthAllyTargeting_IgnoresEnemyHint()
        {
            UnitType owner = CreateUnit(0);
            UnitType ally = CreateUnit(0);
            UnitType enemy = CreateUnit(1);
            SetField(ally, "m_CurrentHp", ally.MaxHp * 0.25f);
            SkillData data = CreateSkill(
                SkillType.Active,
                new LowestHealthAllySkillTargeting(),
                SkillExecutionMode.EffectsOnly,
                null,
                3f,
                new HealSkillEffect());
            SkillRuntime runtime = data.CreateRuntime(owner);
            var targets = new SkillTargetSet();

            bool resolved = runtime.TryResolve(new SkillUseRequest(enemy), targets);

            Assert.That(resolved, Is.True);
            Assert.That(targets.Count, Is.EqualTo(1));
            Assert.That(targets[0].Unit, Is.SameAs(ally));
        }

        [Test]
        public void GroundTargeting_ConvertsUnitHintToGroundPosition()
        {
            UnitType owner = CreateUnit(0);
            UnitType enemy = CreateUnit(1);
            enemy.transform.position = new Vector3(2f, 0f, 1f);
            SkillData data = CreateSkill(
                SkillType.Active,
                new GroundAtTargetSkillTargeting(),
                SkillExecutionMode.EffectsOnly,
                null,
                5f,
                new SpawnVfxSkillEffect());
            SkillRuntime runtime = data.CreateRuntime(owner);
            var targets = new SkillTargetSet();

            bool resolved = runtime.TryResolve(new SkillUseRequest(enemy), targets);

            Assert.That(resolved, Is.True);
            Assert.That(targets.HasGroundPosition, Is.True);
            Assert.That(targets.GroundPosition.x, Is.EqualTo(2f).Within(0.001f));
            Assert.That(targets.GroundPosition.z, Is.EqualTo(1f).Within(0.001f));
        }

        [Test]
        public void SkillCooldown_StartsOnlyWhenEffectSucceeds()
        {
            UnitType owner = CreateUnit(0);
            var healEffect = new HealSkillEffect();
            SetField(healEffect, "m_BaseHeal", 20f);
            SetField(healEffect, "m_AttackPowerRatio", 0f);
            SkillData data = CreateSkill(
                SkillType.Active,
                new SelfSkillTargeting(),
                SkillExecutionMode.EffectsOnly,
                null,
                0f,
                healEffect);
            SetField(data, "m_Cooldown", 3f);
            SkillRuntime runtime = data.CreateRuntime(owner);
            var targets = new SkillTargetSet();
            Assert.That(runtime.TryResolve(new SkillUseRequest(owner), targets), Is.True);

            SkillExecutionResult first = runtime.Execute(targets);

            Assert.That(first, Is.EqualTo(SkillExecutionResult.NoEffect));
            Assert.That(runtime.CurrentCooldown, Is.Zero);
            SetField(owner, "m_CurrentHp", owner.MaxHp * 0.5f);
            runtime.Tick(data.FailureRetryDelay);
            Assert.That(runtime.TryResolve(new SkillUseRequest(owner), targets), Is.True);

            SkillExecutionResult second = runtime.Execute(targets);

            Assert.That(second, Is.EqualTo(SkillExecutionResult.Success));
            Assert.That(owner.CurrentHp, Is.EqualTo(owner.MaxHp * 0.5f + 20f));
            Assert.That(runtime.CurrentCooldown, Is.EqualTo(3f));
        }

        [TestCase(0f, UnitIntentType.BasicAttack)]
        [TestCase(10f, UnitIntentType.Move)]
        public void KingsDrink_FullHealthDoesNotPreventNormalActions(
            float enemyDistance,
            UnitIntentType expectedIntent)
        {
            UnitType owner = CreateKing();
            UnitType enemy = CreateUnit(1);
            enemy.transform.position = new Vector3(enemyDistance, 0f, 0f);
            SkillRuntime runtime = owner.Skills[0];
            var request = new SkillUseRequest(enemy);

            // 실제 왕 에셋의 조건이 AI 판단과 시전 시작 경로 모두에 적용되어야 합니다.
            Assert.That(owner.CanUseSkill(request), Is.False);
            Assert.That(owner.TryUseSkill(request), Is.False);
            Assert.That(owner.IsCastingSkill, Is.False);
            Assert.That(DecisionSystem.Decide(owner, enemy, 1f).Type, Is.EqualTo(expectedIntent));
            Assert.That(runtime.CurrentCooldown, Is.Zero);
            Assert.That(runtime.RetryRemaining, Is.Zero);
        }

        [TestCase(75f)]
        [TestCase(99f)]
        public void KingsDrink_MissingHealthHealsAndStartsCooldown(float initialHp)
        {
            UnitType owner = CreateKing();
            UnitType enemy = CreateUnit(1);
            SetField(owner, "m_CurrentHp", initialHp);
            SkillRuntime runtime = owner.Skills[0];
            var targets = new SkillTargetSet();
            var request = new SkillUseRequest(enemy);

            Assert.That(DecisionSystem.Decide(owner, enemy, 1f).Type, Is.EqualTo(UnitIntentType.CastSkill));
            Assert.That(owner.TryUseSkill(request), Is.True);
            Assert.That(owner.IsCastingSkill, Is.True);
            owner.CancelCasting();

            Assert.That(runtime.TryResolve(request, targets), Is.True);
            Assert.That(targets.Count, Is.EqualTo(1));
            Assert.That(targets[0].Unit, Is.SameAs(owner));

            SkillExecutionResult result = runtime.Execute(targets);

            // 25 회복과 최대 체력 제한, 성공 시에만 시작되는 기존 쿨다운을 함께 검증합니다.
            Assert.That(result, Is.EqualTo(SkillExecutionResult.Success));
            Assert.That(owner.CurrentHp, Is.EqualTo(100f));
            Assert.That(runtime.CurrentCooldown, Is.EqualTo(7f));
            Assert.That(runtime.RetryRemaining, Is.Zero);

            SetField(owner, "m_CurrentHp", 80f);
            Assert.That(owner.CanUseSkill(request), Is.False);
            runtime.Tick(7f);
            Assert.That(owner.CanUseSkill(request), Is.True);

            SetField(owner, "m_CurrentHp", owner.MaxHp);
            Assert.That(owner.CanUseSkill(request), Is.False);
        }

        [Test]
        public void KingsDrink_HealthRestoredBeforeExecutionPreservesFailurePolicy()
        {
            UnitType owner = CreateKing();
            SetField(owner, "m_CurrentHp", 80f);
            SkillRuntime runtime = owner.Skills[0];
            var targets = new SkillTargetSet();
            var request = new SkillUseRequest(owner);
            Assert.That(runtime.TryResolve(request, targets), Is.True);

            // 다른 회복으로 시전 도중 풀피가 되면 완료 시 조건을 다시 검사합니다.
            owner.Heal(20f, owner);
            SkillExecutionResult result = runtime.Execute(targets);

            Assert.That(result, Is.EqualTo(SkillExecutionResult.NoEffect));
            Assert.That(runtime.CurrentCooldown, Is.Zero);
            Assert.That(runtime.RetryRemaining, Is.EqualTo(0.25f));

            runtime.Tick(0.25f);
            Assert.That(runtime.TryResolve(request, targets), Is.False);
            Assert.That(targets.Count, Is.Zero);
            Assert.That(owner.TryUseSkill(request), Is.False);
        }

        [Test]
        public void UnitHandle_BecomesInvalidAfterPoolStyleReinitialize()
        {
            UnitType unit = CreateUnit(0);
            var handle = new UnitHandle(unit);

            unit.Initialize(unit.UnitData, 0);

            Assert.That(handle.IsValid, Is.False);
            Assert.That(handle.Unit, Is.Null);
        }

        [Test]
        public void ShieldStatus_ModifiesTypedDamageWithoutLegacyEffect()
        {
            UnitType target = CreateUnit(0);
            UnitType attacker = CreateUnit(1);
            BuffData shieldData = CreateStatus<BuffData>(new ShieldStatusBehavior(), 5f);
            SetField(shieldData.Behavior, "m_ShieldAmount", 50f);
            target.ApplyStatusEffect(shieldData, target);
            float hp = target.CurrentHp;
            var damage = new DamageContext
            {
                Source = new UnitHandle(attacker),
                Target = target,
                Amount = 20f,
                IsSkill = true
            };

            float applied = target.ApplyDamage(in damage);

            Assert.That(applied, Is.Zero);
            Assert.That(target.CurrentHp, Is.EqualTo(hp));
        }

        [Test]
        public void CounterAttack_DoesNotReactToReactionDamage()
        {
            UnitType owner = CreateUnit(0);
            UnitType attacker = CreateUnit(1);
            var behavior = new CounterAttackSkillBehavior();
            SetField(behavior, "m_AttackPowerRatio", 1f);
            SkillData data = CreateSkill(
                SkillType.Passive,
                new SelfSkillTargeting(),
                SkillExecutionMode.BehaviorOnly,
                behavior,
                0f);
            SkillRuntime runtime = data.CreateRuntime(owner);
            float initialHp = attacker.CurrentHp;
            var first = new SkillTriggerContext
            {
                Trigger = SkillTriggerType.OnDamaged,
                Receiver = new UnitHandle(owner),
                Source = new UnitHandle(attacker),
                Target = new UnitHandle(owner)
            };
            runtime.HandleTrigger(in first);
            float afterFirst = attacker.CurrentHp;
            var reaction = first;
            reaction.Flags = SkillEventFlags.Reaction;

            runtime.HandleTrigger(in reaction);

            Assert.That(afterFirst, Is.LessThan(initialHp));
            Assert.That(attacker.CurrentHp, Is.EqualTo(afterFirst));
        }

        [Test]
        public void StatusRemoval_RecalculatesStunFromActiveData()
        {
            UnitType unit = CreateUnit(0);
            DebuffData stun = CreateStatus<DebuffData>(new StunStatusBehavior(), 2f);

            StatusEffectRuntime runtime = unit.ApplyStatusEffect(stun, unit);

            Assert.That(unit.IsStunned, Is.True);
            unit.RemoveStatusEffect(runtime);
            Assert.That(unit.IsStunned, Is.False);
        }

        [Test]
        public void PrepareForPool_ClearsSkillAndStatusRuntime()
        {
            UnitType unit = CreateUnit(0);
            SkillData skill = CreateSkill(
                SkillType.Passive,
                new SelfSkillTargeting(),
                SkillExecutionMode.BehaviorOnly,
                new LifeStealSkillBehavior(),
                0f);
            BuffData status = CreateStatus<BuffData>(new ShieldStatusBehavior(), 2f);
            SetField(unit.UnitData, "m_SkillDatas", new List<SkillData> { skill });
            unit.Initialize(unit.UnitData, 0);
            unit.ApplyStatusEffect(status, unit);

            typeof(UnitType).GetMethod(
                    "PrepareForPool",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(unit, null);

            Assert.That(unit.Skills, Is.Empty);
            Assert.That(unit.ActiveDataEffects, Is.Empty);
            Assert.That(unit.IsCastingSkill, Is.False);
        }

        [Test]
        public void ProjectileExplosion_AppliesFlatDamageInsideRadius()
        {
            UnitType owner = CreateUnit(0);
            UnitType center = CreateUnit(1);
            UnitType edge = CreateUnit(1);
            UnitType outside = CreateUnit(1);
            center.transform.position = Vector3.zero;
            edge.transform.position = new Vector3(0.9f, 0f, 0f);
            outside.transform.position = new Vector3(1.1f, 0f, 0f);
            SetDefense(center, 0f);
            SetDefense(edge, 0f);
            SetDefense(outside, 0f);

            var effect = new SpawnProjectileSkillEffect();
            SetField(effect, "m_BaseDamage", 20f);
            SetField(effect, "m_AttackPowerRatio", 0f);
            SetField(effect, "m_ExplosionRadius", 1f);
            SetField(effect, "m_CriticalChance", 0f);
            var payload = new ProjectileImpactPayload(
                new UnitHandle(owner),
                owner.Team,
                20f,
                false,
                true,
                false,
                effect);

            Assert.That(effect.ApplyImpact(in payload, center, Vector3.zero), Is.True);
            Assert.That(center.CurrentHp, Is.EqualTo(80f));
            Assert.That(edge.CurrentHp, Is.EqualTo(80f));
            Assert.That(outside.CurrentHp, Is.EqualTo(100f));
        }

        /// <summary>실제 왕 데이터에 연결된 스킬을 복제하고 회복 VFX만 제외하여 검증합니다.</summary>
        private UnitType CreateKing()
        {
            UnitData kingData = AssetDatabase.LoadAssetAtPath<UnitData>(
                "Assets/ScriptableObject/Unit/Unit_Base/UnitData_King.asset");
            SkillData drinkData = AssetDatabase.LoadAssetAtPath<SkillData>(
                "Assets/ScriptableObject/Unit/Unit_Skill/Skill_Kings_Drink.asset");

            Assert.That(kingData, Is.Not.Null);
            Assert.That(drinkData, Is.Not.Null);
            Assert.That(kingData.SkillDatas.Count, Is.EqualTo(1));
            Assert.That(kingData.SkillDatas[0], Is.SameAs(drinkData));
            Assert.That(drinkData.IsValid(), Is.True);
            Assert.That(drinkData.ExecutionMode, Is.EqualTo(SkillExecutionMode.BehaviorThenEffects));
            Assert.That(drinkData.Behavior, Is.TypeOf<RequireMissingHealthSkillBehavior>());
            Assert.That(drinkData.Description, Does.Contain("25"));
            Assert.That(drinkData.CastTime, Is.EqualTo(1.2f));

            SkillData skill = Object.Instantiate(drinkData);
            m_Created.Add(skill);

            // 공유 에셋은 변경하지 않고 테스트에서만 회복 VFX 생성을 생략합니다.
            Assert.That(skill.Effects.Count, Is.EqualTo(1));
            Assert.That(skill.Effects[0], Is.TypeOf<HealSkillEffect>());
            SetField(skill.Effects[0], "m_HealVfxPrefab", null);

            UnitType owner = CreateUnit(0);
            SetField(owner.UnitData, "m_SkillDatas", new List<SkillData> { skill });
            owner.Initialize(owner.UnitData, 0);
            return owner;
        }

        private UnitType CreateUnit(int team)
        {
            UnitData data = ScriptableObject.CreateInstance<UnitData>();
            m_Created.Add(data);
            SetField(data, "m_BaseStat", UnitStat.Default);
            var gameObject = new GameObject($"Unit_{team}");
            m_Created.Add(gameObject);
            gameObject.AddComponent<BoxCollider>();
            UnitType unit = gameObject.AddComponent<UnitType>();
            unit.Initialize(data, team);
            return unit;
        }

        private static void SetDefense(UnitType unit, float defense)
        {
            UnitStat stat = unit.UnitData.BaseStat;
            stat.defense = defense;
            SetField(unit.UnitData, "m_BaseStat", stat);
            unit.Initialize(unit.UnitData, unit.Team);
        }

        private SkillData CreateSkill(
            SkillType type,
            SkillTargetingDefinition targeting,
            SkillExecutionMode mode,
            SkillBehaviorDefinition behavior,
            float range,
            params SkillEffectDefinition[] effects)
        {
            SkillData data = ScriptableObject.CreateInstance<SkillData>();
            m_Created.Add(data);
            SetField(data, "m_SkillName", "Test");
            SetField(data, "m_SkillType", type);
            SetField(data, "m_Range", range);
            SetField(data, "m_ExecutionMode", mode);
            SetField(data, "m_Targeting", targeting);
            SetField(data, "m_Behavior", behavior);
            SetField(data, "m_Effects", new List<SkillEffectDefinition>(effects));
            return data;
        }

        private T CreateStatus<T>(StatusEffectBehaviorDefinition behavior, float duration)
            where T : StatusEffectData
        {
            T data = ScriptableObject.CreateInstance<T>();
            m_Created.Add(data);
            SetField(data, "m_EffectName", "Test");
            SetField(data, "m_Duration", duration);
            SetField(data, "m_Behavior", behavior);
            return data;
        }

        private static void SetField(object target, string name, object value)
        {
            System.Type type = target.GetType();
            FieldInfo field = null;
            while (type != null && field == null)
            {
                field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                type = type.BaseType;
            }
            Assert.That(field, Is.Not.Null, $"Field not found: {name}");
            field.SetValue(target, value);
        }
    }
}
#endif
