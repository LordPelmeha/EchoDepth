# Решения (отступления от GDD / плана)

## 2026-11-29 — K4: ссылка AggressionSettings перенесена с ListenerSettings на EnemyAggression

- **Что:** В `BEAM_TASKS_round1.md` таблица предполагала ссылку `Aggression` (AggressionSettings) внутри `ListenerSettings`. В K4 ссылка назначается напрямую на компонент `EnemyAggression` (`[SerializeField] private AggressionSettings _aggressionSettings`), как `PhysicsLayers` на `EnemyBase`. В `ListenerSettings` поля агрессии нет.
- **Почему:** единый паттерн с `PhysicsLayers` на компоненте; меньше связей между SO; агрессия — свойство компонента `EnemyAggression`, а не listener-настроек. Отклонение зафиксировано в плане K4 (раздел 5).

## 2026-11-29 — K4: значения AggressiveMultiplier / ArrivalDistance / PostStunTargetUpdateDistance / MoveRayLength / AvoidanceAngle

- **Что:** Поля `AggressiveMultiplier` (0.7), `ArrivalDistance` (0.2), `PostStunTargetUpdateDistance` (0.5), `MoveRayLength` (1), `AvoidanceAngle` (45) перенесены в SO как есть из кода. Значения подтверждены инспектором для полей, которые там существовали (`DecayRate`, `SlowThreshold`, `FastThreshold`, `InterestMax`, `BlockByWalls`, `PatrolSpeed`, `SlowChaseSpeed`, `FastChaseSpeed`, `StunRestDuration`, `StunAwakeningDuration`, `StunRecoveryDuration`, `PostStunDuration`, `PostStunSpeedMultiplier`, `StuckDistance`, `StuckTime`, `WaitTimeMin`, `WaitTimeMax`); для перечисленных выше — кодовые, лид заполнит ассеты этими значениями.
- **Почему:** K4 требует убрать числовые литералы; значения взяты из кода (совпадают с фактическим поведением). Лид может скорректировать в ассетах.

## 2026-11-29 — K4: _patrolRadius кодовый дефолт выровнен до 4

- **Что:** `PatrolArea._patrolRadius` кодовый дефолт изменён с 5 на 4 (совпадает с инспектором SampleScene).
- **Почему:** устранить расхождение код/сцена, отмеченное в плане K4 (раздел 3/11). Поле остаётся на компоненте (размещение).
