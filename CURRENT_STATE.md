# Текущее состояние проекта «Эхо во тьме» (Echo in the Dark)

> Документ описывает фактическое состояние кодовой базы и игры на момент анализа (ветка `enemy`, HEAD `08d7928`, рабочее дерево с незакоммиченными изменениями K3/K4).  
> Движок: **Unity 6000.3.14f1** (Unity 6), **URP 17.3.0** (2D Renderer), Cinemachine 3.1.7, Input System 1.19.0.

---

## 1. Общая информация

- **Название:** Echo in the Dark / «Эхо во тьме».
- **Жанр (по GDD):** тактический стелс-рогалик в темноте, где «зрение» даёт звук (эхолокация).
- **Платформа:** PC (клавиатура + мышь), Unity 2D top-down.
- **Репозиторий:** локальный git, ветка `enemy` (от `main`), удалённый `origin/enemy`.
- **Текущий этап:** прототип ядра. Реализованы эхолокация (многоволновая), звук игрока, базовый враг «Слухач» (ListenerAI) с агрессией, патрулированием, оглушением тазером. Процедурная генерация, инвентарь, мета-прогрессия, лагерь, другие враги — не реализованы.
- **Тестовая сцена:** `Assets/Scenes/SampleScene.unity` (единственная сцена в Build Settings).

---

## 2. Структура проекта

```
E:\Echo Depth
├── Assets
│   ├── AB/                     # Плагин AnkleBreaker MCP for Unity (редакторский, не игра)
│   ├── Materials/              # Материалы (EchoWave, EchoMask, стены, пол, враг, лут, игрок)
│   ├── Prefabs/                # Player.prefab
│   ├── Scenes/                 # SampleScene.unity
│   ├── Scripts/
│   │   ├── Audio/              # Эхо-система и звук
│   │   ├── Config/             # EchoSettings, PhysicsLayers (SO)
│   │   ├── Enemy/              # Враги и AI
│   │   ├── Interfaces/         # IStunnable
│   │   ├── Inventory/          # Inventory, InventoryManager
│   │   ├── Interaction/        # IInteractable, InteractionRegistry, InteractionController, KeycardPickup, LevelExitDoor
│   │   ├── Scenes/             # SceneNames, SafeZoneSpawnCheck
│   │   └── Player/             # Игрок, движение, звук, тазер
│   ├── Settings/               # URP 2D renderer, профили, Config/*.asset
│   ├── Tests/                  # Editor/ — EditMode-тесты (WaveSelectionTests)
│   ├── Shaders/                # EchoReveal.shader
│   └── Sprites/                # WhiteSquare
├── Packages/                   # manifest.json (Unity-пакеты)
├── ProjectSettings/            # Настройки проекта, TagManager (слои)
├── DevPlan.md                  # План шага 1
├── DevPlanStep3.md             # План шага 3 (многоволновое эхо + звук игрока)
├── DisDoc.md                   # Game Design Document
├── PROJECT_PLAN.md             # Годовой план разработки
├── Plan_2Weeks.md              # 2-недельный план
└── README.md
```

Ключевые документы: `DisDoc.md` (GDD), `PROJECT_PLAN.md` (roadmap), `DevPlan.md`, `DevPlanStep3.md`, `Plan_2Weeks.md`.

---

## 3. Архитектура

### 3.1. Общие принципы

- **Компонентная архитектура Unity**: логика разбита на MonoBehaviour-компоненты, навешанные на GameObject'ы сцены.
- **Синглтоны**: `EchoSystem.Instance`, `SoundManager.Instance` — глобальные точки доступа.
- **Событийная модель звука**: `SoundManager.EmitSound(...)` создаёт `SoundEvent`, рассылает его всем `ISoundListener` в радиусе, и при необходимости запускает эхо-волну через `EchoSystem`.
- **Визуализация эха — шейдерная**: `EchoReveal.shader` (URP 2D) читает глобальные массивы Unity (`_WaveCenters`, `_WaveRadii`, `_WaveEnergies`, `_OccluderData`) и заливает объекты внутри волн (не контур).
- **AI врага**: двухслойная — `EnemyAggression` (интерес/агрессия, реакция на эхо-волны) + `ListenerAI` (машина состояний движения: патруль/преследование/возврат/оглушение).

### 3.2. Поток данных (эхо)

```
Ввод игрока (WASD / Sprint / Space / ЛКМ)
  → PlayerMovement (Rigidbody2D.linearVelocity)
   → PlayerSoundSystem (шаги/бег по дистанции, щелчок по OnEcho)
      → SoundManager.EmitSound(pos, radius, loudness, type, source, clip, volume, createEchoWave)
         → пул 8 AudioSource: PlayOneShot(clip, volume) при clip != null; позиция = event position
         → (если createEchoWave) EchoSystem.TriggerEcho(maxRadius) (no-op при null/disabled EchoSettings)
        → Physics2D.OverlapCircleNonAlloc → ISoundListener.OnSoundHeard(evt)
        → registered listeners fallback (дистанция)
  → EchoSystem.Update()
     → обновление WaveFront (Radius += speed*dt, Energy = Clamp01(1-Age/LifeTime))
     → сбор окклюдеров (Collider2D со SpriteRenderer, материал EchoReveal, без EnemyBase/ListenerAI)
     → отрисовка колец LineRenderer (до 96 сегментов, 64 точки)
     → запись глобалей шейдера (_WaveCount, _WaveCenters[32], _WaveRadii[16], _WaveEnergies[16], _OccluderCount, _OccluderData[256])
  → EchoReveal.shader (на материалах стен/пола/врага/лута) подсвечивает пиксели внутри волн, с учётом окклюзии AABB
```

### 3.3. Поток данных (враг Listener)

```
EchoSystem.GetActiveWaves() → EnemyAggression.Update()
   → для каждой новой волны (по Id): проверка достижения волной врага и отсутствия стены
   → при попадании: _currentInterest += wave.Energy, LastHeardPos = wave.Origin
   → ListenerAI реагирует на interest/LastHeardPos (ChasingSlow/ChasingFast/Returning)
```

Примечание: `EnemyHearing` и `EnemyAI` удалены (A6). Реакция на звук идёт только через волны `EchoSystem` → `EnemyAggression`.

---

## 4. Реализованные системы (по файлам)

### 4.1. Аудио и эхолокация (`Assets/Scripts/Audio/`)

#### `EchoSystem.cs` — центральная система эхолокации
- Singleton `Instance`.
- `[ExecuteAlways]`, управляет глобалом `_EditMode` (1 в редакторе, 0 в игре).
- Параметры `_EchoSpeed`, `RingWidth`, `RingPointCount`, `MaxRingSegments` берутся из `EchoSettings` SO; ссылка `_Player`.
- Список `WaveFront` (активные фронты), `_nextWaveId`.
- Массивы окклюдеров `_occluderData[256]` (64 AABB), `_occluderCount`.
- Пул `LineRenderer` (до `MaxRingSegments` из SO, по умолчанию 96; `RingPointCount` из SO, по умолчанию 64), создаётся в `Awake` только в Play Mode. `MaxRingSegments` — общий пул рендереров дуг всех волн (не лимит волн): сначала главные дуги от новейших волн к старейшим, затем дополнительные дуги в том же порядке; самые старые теряют кольцо первыми.
- `Update()`:
  - Обновляет каждый фронт: `Age += dt`, `Radius += speed*dt`, `Energy = Clamp01(1 - Age/LifeTime)`, `LifeTime = MaxRadius/speed`; удаляет при `Energy <= 0`.
  - Собирает окклюдеры: все `Collider2D` со `SpriteRenderer`, материал которых использует шейдер `Echo Depth/EchoReveal`; исключает объекты с `EnemyBase`/`ListenerAI` и имена, содержащие "Enemy".
  - Рисует кольца дугами: видимость точек считается по источнику A (рёбра полигонов стен из снимка `WallPolygonProvider`, двухступенчатое отсечение по AABB коллайдера и ребра; источник внутри коллайдера по правилу чётности — коллайдер пропускается) плюс источник B (спрайтовые AABB, slab-тест); затем хордный проход по источнику A гасит обе точки пары при пересечении хорды стеной. Видимость кэшируется по волнам между главным и дополнительным проходами выдачи рендереров. Полная окружность — один рендерер с `loop`, дуги короче 2 точек не рисуются. Заливка/подсветка шейдера по-прежнему только источник B — временное расхождение «кольцо оборвано, заливка за стеной светится» ожидаемо.
  - В шейдер передаёт 16 самых новых фронтов (по `Id`) через `SelectForShader`.
- `TriggerEcho(float maxRadius)` — создаёт новый `WaveFront`; no-op при `_echoSettings == null` или отключённом компоненте (ошибка залогирована в `Awake`).
- Публичный `GetActiveWaves()`.

#### `WaveFront.cs`
Структура фронта: `Id`, `Origin` (Vector2), `Radius`, `Speed`, `Energy`, `Age`, `MaxRadius`, `Owner`, `Power`, `Color`, `IsPlayerWave`.

#### `SoundManager.cs`
- Singleton `Instance`.
- `EmitSound(SoundProfile profile, Vector3 position, GameObject source, SoundType type, bool createEchoWave)` — единственная перегрузка: проигрывает `profile.Clip` с радиусом `profile.MaxRadius` и громкостью `profile.Volume`, при `createEchoWave` создаёт эхо-волну и рассылает `SoundEvent` (Loudness = `profile.Volume`).
- Старые сигнатуры (4-арг профиль и 8-арг legacy) удалены после миграции `Taser` и `PlayerSoundSystem`; все пути ведут через внутренний `EmitSoundInternal`.
- `EmitSoundInternal`: `PlayOneShot` пропускается только при `clip == null`; `EchoSystem.TriggerEcho(radius)` и рассылка `SoundEvent` выполняются всегда; предупреждение о пустом `clip` логируется один раз.
- `RegisterListener`/`UnregisterListener`.
- Буфер `s_Results[64]`.

#### `SoundEvent.cs`, `SoundType.cs`, `ISoundListener.cs`
- `SoundEvent`: Position, Radius, Loudness, Type, Source, Time.
- `SoundType`: Step, Run, Click, Throw, Explosion, EcholocatorClick, MimicCopy, Taser.
- `ISoundListener`: `OnSoundHeard(SoundEvent)`.

### 4.2. Игрок (`Assets/Scripts/Player/`)

#### `PlayerMovement.cs`
- `Rigidbody2D`; скорость из `PlayerMovementSettings` SO (`WalkSpeed`/`RunSpeed`, кодовые дефолты 5/8); при неназначенном ассете — `Debug.LogError` в `Awake` один раз, `FixedUpdate` возвращается без логирования.
- Input System: `OnMove(InputValue)`.
- `IsSprinting()` читает действие "Sprint".
- `FixedUpdate`: скорость = sprint ? `_movementSettings.RunSpeed` : `_movementSettings.WalkSpeed`; `rb.linearVelocity = moveInput.normalized * speed`.

#### `PlayerSoundSystem.cs`
- Звук через `SoundManager` без локального `PlaySound`/`PlayOneShot`.
- Три профиля `SoundProfile` (SO): `_StepProfile`, `_RunProfile`, `_ClickProfile` (назначаются через ассеты; значения по таблице инспектора: шаг MaxRadius/Distance/Volume 3/3/0.3, бег 4/4/0.6, клик MaxRadius/Volume 9/1, кулдаун 3 с).
- `Awake`: `_LastPosition = transform.position`, `_click = new ClickCooldown()`, валидация `Distance > 0` у `_StepProfile`/`_RunProfile` (ошибка один раз, невалидный профиль не используется — защита от зацикливания `while`).
- `Update`: `_click.Tick(dt)`; `moved` фиксируется до присваивания `_LastPosition`; шаги по `Distance` текущего профиля (спринт → `_RunProfile.Distance`, иначе `_StepProfile.Distance`) через `PlayFootstep`.
- `OnEcho`: клик звучит и создаёт эхо-волну только если `_click.TryStart(_ClickProfile.CooldownSec)` — при кулдауне ничего не звучит и волны нет.
- `EmitPlayerSound(profile, type)`: `SoundManager.Instance == null` → `Debug.LogError` и `return`.

#### `Taser.cs`
- Параметры берутся из `TaserSettings` SO (`_taserSettings`, назначается в инспекторе): `_maxCharges=3`, перезарядка `_rechargeTime=20` сек при расходе всех, `_range=8`, `_noiseRadius=4`, `_createEchoWave=true`, `_beamDuration=0.15`. Маска луча — `PhysicsLayers.ShotHitMask` (`_physicsLayers`, Walls + Default), вместо `LayerMask.GetMask("Walls", "Default")`.
- Звук выстрела через `_taserSettings.ShotProfile` (`SoundProfile`, ссылка на ассет профиля) и 5-арг `SoundManager.EmitSound(profile, position, source, SoundType.Taser, createEchoWave)`; громкость = `ShotProfile.Volume` (0.5). При null-настройках/профиле — `Debug.LogError` один раз, выстрел продолжается без звука.
- Выстрел по `OnAttack` (ЛКМ/атака): луч `Physics2D.RaycastAll` по `_physicsLayers.ShotHitMask`, ближайший коллайдер; если реализует `IStunnable` — вызывает `Stun(sourcePosition)`.
- Визуальный луч: `LineRenderer` на 2 точки, включается на `_beamDuration`.
- ЛКМ-позиция берётся из `Mouse.current` (Input System), fallback — позиция игрока.

### 4.3. Враги (`Assets/Scripts/Enemy/`)

#### `EnemyBase.cs`
- Базовый абстрактный класс: ссылки `_Rigidbody`, `_SpriteRenderer`, `_Collider`, `_physicsLayers` (PhysicsLayers).
- EnemyBaseSettings хранит NavigationCell (0.5), NodesPerStep (48 на врага), RepathInterval (0.25 с), StuckDistance, StuckTime и ArrivalDistance.
- Генерация спрайта-заглушки (красный квадрат 32×32), если спрайт не назначен.
- EnemyRoute проверяет прямой путь через BoxCast по WallMask с габаритами врага. При препятствии запускается пошаговый A* на общей сетке статических стен. После изменения геометрии требуется обновить снимок WallPolygonProvider.Capture().
- Застревание определяется по прогрессу к очередной точке на физических шагах движения. После отказа маршрута погоня блокируется до нового сигнала или снижения интереса ниже порога.
- `ClearStuck()`.
- Видимость врага: EnemyBase проверяет все активные чужие волны через ближайшую точку спрайта и Physics2D.Raycast по WallMask. Первая успешная проверка каждой волны запускает индивидуальное затухание от Power до 0 за HighlightDuration профиля, начиная с момента попадания. Повторное попадание той же волны не обновляет таймер. Пересекающиеся подсветки объединяются по максимуму яркости. MaterialPropertyBlock передаёт яркость в отдельную ветку EchoReveal. ClearAllWaves сбрасывает подсветку врагов. В проходе EchoReveal используется Cull Off, поскольку flipX при движении влево меняет ориентацию спрайта и при Cull Back он исчезает.

#### `EnemyAggression.cs`
- Отслеживает интерес врага (`_currentInterest`) на основе эхо-волн из `EchoSystem`.
- Параметры (`DecayRate`, пороги slow/fast, `InterestMax`, `BlockByWalls`, `InterestGainMultiplier`) — из `AggressionSettings` SO (`_aggressionSettings`); стена — из `PhysicsLayers.WallMask` (`_physicsLayers`). `_wallMask` удалён (K4).
- В `Update`: интерес затухает (всегда, в т.ч. в стане); для каждой новой волны (по `Id`) проверяет, достигла ли волна врага, в слухе ли он и нет ли стены; при попадании увеличивает интерес на `ComputeInterestGain(wave.Energy, InterestGainMultiplier)` (множитель — только для волн), запоминает `LastHeardPos = wave.Origin`. `AddInterest` (ретрансляция) — без множителя.
- Во время стана интерес только затухает. Каждый принятый положительный сигнал обновляет GainVersion и точку шума даже на максимуме интереса.
- Слух: базовый радиус задаётся один раз Слухачом через `SetBaseHearingRadius` (единственная точка валидации: ≤0/NaN → LogError один раз, база 0); текущий радиус — гейт волн. Эхолокатор выставляет текущий каждый кадр сам.
- `IsAggressive`, `SetAggressive`, эффективные пороги (`EffectiveThreshold`, ×`AggressiveMultiplier` в агрессивном режиме).
- Отслеживает обработанные волны в `HashSet<int>`.

#### `ListenerAI.cs`
- Наследует `EnemyBase`, реализует `IStunnable`. Основной враг «Слухач».
- Параметры скоростей/стана/пост-стана — из `ListenerSettings` SO (`_listenerSettings`, наследует `EnemyBaseSettings`); ссылка `_aggression` на `EnemyAggression`. Времена ожидания патруля (`WaitTimeMin/Max`) — из `ListenerSettings` (раньше в `PatrolArea`).
- Состояния: Patrolling, ChasingSlow, ChasingFast, Returning, Stunned, Waiting. Пауза патруля и восстановление после удара независимы.
- Фазы оглушения: `Rest` (`StunRestDuration`), `Awakening` (`StunAwakeningDuration`), `Recovery` (`StunRecoveryDuration`), затем `EndStun`.
- Патрулирование: по `PatrolArea`, ожидание `WaitTimeMin..WaitTimeMax`.
- Преследование: к `LastHeardPos` через `PatrolArea.GetReachablePoint`.
- Пост-оглушение: `PostStunDuration` ускорения ×`PostStunSpeedMultiplier`, агрессивный режим, слух ×`PostStunHearingMultiplier` (база — `ListenerSettings.HearingRadius`, восстанавливается по истечении окна).
- После стана всегда идёт к точке выстрела (`ComputePostStunTarget`, достижимость — `PatrolArea.GetReachablePoint`); старый интерес погоню не запускает: гейт `_postStunChaseGate` снимается только новым приростом (`GainVersion`) или падением интереса ниже эффективного медленного порога, прибытие к точке гейт не снимает.
- В стане: интерес заблокирован, слух 0 (повторный стан обновляет `_stunSource`).
- Визуал через `MaterialPropertyBlock` (`_ContourColor`).
- `Stun(sourcePosition)`: если уже оглушён — продлевает фазу Rest; иначе начинает оглушение.
- Реакция на интерес: `interest >= fastThreshold → ChasingFast`, `>= slowThreshold → ChasingSlow`, `< slowThreshold` при преследовании → `Returning`; вход в погоню из патруля — под предусловием `ShouldChaseFromPatrol`.
- Застревание во время преследования → `Returning`.

#### `EcholocatorEnemy.cs`
- Эхолокатор медленно проверяет последнюю обнаруженную позицию, чаще щёлкает при тревоге и возвращается к патрулю при потере интереса. Импульс проверяет движение игрока при встрече фронта с игроком и учитывает стену между источником и игроком.
- Ретрансляция вариант A: сосед получает `NeighborInterestGain` (без множителя), только если игрок в его радиусе слуха и нет стен игрок→получатель и эхолокатор→получатель; заблокированный флагом получатель пропускается всегда. `LastHeardPos` получателя = позиция игрока.
- Пост-стан паритет со Слухачом: интерес заблокирован в стане, цель после стана — точка выстрела, гейт погони тот же; окно `_postStunDuration` — скорости ×`PostStunSpeedMultiplier`, радиус клика ×`PostStunClickRadiusMultiplier` (единый `currentWaveRadius`: слух, волна, ретрансляция).
- Застревание в погоне → `Patrolling`.

#### Открытые вопросы (баланс ИИ)
- Щелчок R=20 при слухе Слухача 6 — осознанное расхождение с DisDoc (§3.1: щелчок ~5 клеток); читаемость границы слуха на Play Mode не проверена.
- `EchoSpeed` = 5 в ассете канонично; таблица фактов в `BEAM_TASKS_round1.md` устарела (там 7).
- `HighlightDuration` щелчка 1.5 ставит лид в ассете `SoundProfile_Click` (сейчас дефолт поля 2).

#### `PatrolArea.cs`
- Зона патрулирования: центр, радиус (`_patrolRadius`, остаётся на компоненте), маска стен через `PhysicsLayers`.
- PickNextPoint выбирает исходную точку в круге. EnemyRoute ищет обход и для патруля, и для погони, и для возврата после стана.
- Оба врага обрабатывают Enter и Stay через отложенный удар. PlayerHealthSettings.InvulnerabilityDuration задаёт общую защиту после попадания (1 с).
- Времена ожидания (`MinWaitTime`/`MaxWaitTime`) перенесены в `ListenerSettings` (K4); поля удалены.

#### `PatrolPath.cs`
- Массив `_Waypoints` (Transform[]), гизмо-отрисовка маршрута.

### 4.4. Интерфейсы

#### `Interfaces/IStunnable.cs`
- `Stun(Vector3 sourcePosition)`.

### 4.5. Визуал

#### `Shaders/EchoReveal.shader` (URP 2D, `Universal2D` light mode)
- Свойства: `_MainTex`, `_ContourColor`.
- Глобальные данные (CBUFFER `GlobalEchoData`): `_WaveCount`, `_WaveCenters[32]`, `_WaveRadii[16]`, `_WaveEnergies[16]`, `_OccluderCount`, `_OccluderData[256]`, `_EditMode`.
- В Edit Mode (`_EditMode > 0.5`) — показывает спрайт с `_ContourColor`.
- В Play Mode:
  - Для каждого пикселя и каждой волны: если `waveDelta = radius - dist >= 0` (внутри волны) — кандидат на подсветку с brightness = energy.
  - Окклюзия: AABB-тест (slab method) для каждого окклюдера; если окклюдер строго между origin и пикселем (`tmin > 0.001`, `tmax < 1.0`) — волна блокируется. Самообъект (пиксель внутри его AABB) пропускается.
  - Максимум brightness по волнам; если <= 0 — discard.
  - Итоговый цвет = `_ContourColor.rgb * brightness * tex.rgb`, альфа = `tex.a`.
- Подсветка «внутри объекта» (не контур), без отражений/рейкастов.

#### Материалы
- `Mat_EchoReveal`-подобные: `Mat_EchoWave`, `Mat_EchoWaveLine`, `Mat_EchoWaveMask`, `Mat_EchoMaskVisual_Unlit`, `Mat_WallOccluder`, `Mat_Walls`, `Mat_FloorBlack`, `Mat_Player`, `Mat_Enemy`, `Mat_Loot`.

#### Слои (TagManager)
- Слои: `Default`, `Walls`, `EchoMask`, `EchoLitMask`, `EchoMaskVisualLayer`.
- Сортировочные слои: `Default`, `MaskVisual`.

---

## 5. Сцена SampleScene (состав)

Объекты верхнего уровня (по имени):
- `Main Camera`, `CM vcam1` (Cinemachine 2D).
- `Global Light 2D` (глобальный свет, низкая интенсивность).
- `EchoManager` (EchoSystem).
- `SoundManager`.
- `Player` (PlayerMovement, PlayerSoundSystem, Taser, Rigidbody2D, Collider2D, SpriteRenderer, Light2D halo, дочерний `TaserBeam` LineRenderer).
- `Player Halo`.
- `Enemy` (ListenerAI, EnemyAggression, PatrolArea, SpriteRenderer, Rigidbody2D, Collider2D) + `Waypoints`/`Waypoint_0..3`.
- `Loot` (тестовый объект с материалом EchoReveal).
- `LevelGeometry`: `Floor`, стены `WallLeft (0..5)`, `WallRight`, `WallTop`, `WallBottom`.
- `EchoWave`, `EchoWaveQuad` (тестовые/визуальные объекты).
- Примечание: все `AudioClip` в сцене null; `MaxRadius`/`EchoDistance` в инспекторе могут отличаться от кодовых дефолтов.

---

## 6. Ввод (Input System)

Файл `Assets/InputSystem_Actions.inputactions` (назначен в EditorBuildSettings). Действия, используемые кодом:
- `Move` → `PlayerMovement.OnMove`, `PlayerSoundSystem.OnMove`.
- `Sprint` → проверяется в `PlayerMovement.IsSprinting()` и `PlayerSoundSystem`.
- `Echo` → `PlayerSoundSystem.OnEcho` (щелчок).
- `Attack` → `Taser.OnAttack` (выстрел тазером).
- `Mouse` (позиция) → `Taser` (Input System `Mouse.current`).

---

## 7. Зависимости (Packages)

Ключевые: URP 17.3.0, Input System 1.19.0, Cinemachine 3.1.7, 2D Sprite/Animation/Tilemap, Test Framework 1.6.0, AnkleBreaker MCP for Unity (редакторский плагин, не часть игры).

---

## 8. Статус относительно плана

Реализовано (по `DevPlan.md` / `DevPlanStep3.md` / `PROJECT_PLAN.md`):
- [x] Unity 2D URP проект, тестовая сцена.
- [x] Движение игрока (WASD), коллизии, спринт.
- [x] Камера Cinemachine 2D (следование, демпфирование).
- [x] Глобальный свет (тёмная сцена) + ореол игрока.
- [x] Многоволновая эхолокация (до 16 фронтов), затухание по энергии.
- [x] Подсветка внутри объектов (не контуры) через шейдер.
- [x] Окклюзия объектами (AABB).
- [x] Звук игрока: профили `SoundProfile` (шаг/бег/клик), шаги по `Distance` профиля, кулдаун щелчка 3 с через `ClickCooldown` (клипы по-прежнему null — заглушки).
- [x] Каждый звук порождает эхо-фронт с соответствующим MaxRadius.
- [x] SoundManager с рассылкой SoundEvent слушателям.
- [x] Базовый враг «Слухач»: патрулирование по зоне, реакция на эхо-волны, агрессия, преследование slow/fast, возврат.
- [x] Эхолокатор: патруль, обнаружение движения на фронте, ретрансляция, медленное приближение, усиление после стана.
- [x] Оглушение тазером (фазы Rest/Awakening/Recovery, визуал, пост-оглушение).
- [x] Тазер: заряды, перезарядка, луч, шум; параметры перенесены в `TaserSettings` SO (K3).
- [x] Патрульная зона (PatrolArea) со случайными точками и проверкой стен.

Не реализовано (по GDD/roadmap):
- [ ] Процедурная генерация этажей (комнаты + коридоры).
- [ ] Другие враги: Дрожащий, Мимик, босс «Тишина».
- [ ] Инвентарь/слоты предметов (камень, сонар-импульс, шок-заряд, приманка, световая вспышка).
- [ ] Лагерь/сейф-зона, чекпоинты, мета-прогрессия (ящик припасов, чертежи).
- [ ] UI (меню, слоты, счётчики).
- [ ] Звуковой дизайн завершён частично. В Level1 у игрока один слушатель FMOD и Steam Audio. Rock_throw и Sonar добавлены без игровых триггеров.
- [ ] Призрак-память карты (тусклые контуры после затухания).
- [ ] Аккустика этажей (распространение звука в зависимости от геометрии).
- [x] Контактный урон: 2 HP, по 1 за удар, при смерти загружается MainMenu.
- [x] В Level1 подключены FMOD-события шагов, бега, щелчка, тазера и смерти игрока. Оба Эхолокатора используют визуал паука. На каждом цикле Walk вместе звучат EL_Steps и SP_walk, при испускании волны — EL_Clicks, при запуске анимации атаки — SP_mandibles, при входе в оглушение — SP_stun.
- [ ] Анимации Слухача.
- [ ] Разделение шум/видимость (NoiseRadius vs VisibilityRadius).
- [x] Кулдаун щелчка 3 с (ClickCooldown).
- [x] Эхо-волны Слухача: испускание по пройденной дистанции (ListenerEchoSettings SO), красный цвет, фильтрация в EnemyAggression, 8+8 выбор в шейдере.
- [x] Level exit (keycard door) + inventory: Inventory/InventoryManager, InteractionRegistry/InteractionController, KeycardPickup, LevelExitDoor, SceneNames, SafeZoneSpawnCheck.
- [x] Цель после стана (`_postStunTarget`): враг идёт к точке выстрела; гейт погони не даёт старому интересу запустить погоню.
- [ ] Главное меню.

---

## 9. Технические заметки и известные проблемы

- `EnemyAI`, `EnemyHearing`, `EchoInputReceiver` удалены (A6).
- `Taser` при отсутствии `_beam` создаёт `LineRenderer` вручную; материал может быть null — есть fallback на `Sprites/Default`.
- Окклюдеры собираются каждый кадр через `Object.FindObjectsOfType<Collider2D>()` (до A5) — потенциальная проблема производительности на больших сценах.
- Шейдер получает 16 самых новых фронтов (по `Id`) через `SelectForShader`; остальные живут в списке, но не передаются.
- Пул LineRenderer — до `MaxRingSegments` (по умолчанию 96) сегментов, `RingPointCount` (по умолчанию 64) точек.
- Рабочая копия: изменения A1–A2–A6–K1–K2–K3–K4 применены (K4: параметры врагов в `EnemyBaseSettings`/`AggressionSettings`/`ListenerSettings` SO; `_wallMask` в `EnemyAggression` переведён на `PhysicsLayers.WallMask`; `PatrolArea` потерял `Min/MaxWaitTime`). Ассеты `EchoSettings`/`PhysicsLayers`/`TaserSettings`/`EnemyBaseSettings`/`AggressionSettings`/`ListenerSettings` создаются лидом (ожидает проверки).
- Ветка `enemy` содержит коммиты `base enemy` и `emproved enemy and added taser` поверх `main`.

---

## 10. Ключевые файлы для дальнейшей работы

| Файл | Роль |
|---|---|
| `Assets/Scripts/Config/EchoSettings.cs` | SO настроек эха |
| `Assets/Scripts/Config/PhysicsLayers.cs` | SO масок слоёв |
| `Assets/Scripts/Audio/EchoSystem.cs` | Центр эхолокации |
| `Assets/Scripts/Audio/SoundManager.cs` | Рассылка звуков |
| `Assets/Scripts/Audio/ClickCooldown.cs` | Кулдаун щелчка (чистый класс, без Unity) |
| `Assets/Scripts/Config/SoundProfile.cs` | Профиль звука (SO) |
| `Assets/Scripts/Config/TaserSettings.cs` | Настройки тазера (SO: заряды, перезарядка, дистанция, шум, луч, профиль выстрела) |
| `Assets/Scripts/Config/PlayerMovementSettings.cs` | Скорости движения игрока (SO) |
| `Assets/Scripts/Player/PlayerSoundSystem.cs` | Звук игрока |
| `Assets/Scripts/Player/Taser.cs` | Тазер |
| `Assets/Scripts/Enemy/ListenerAI.cs` | AI Слухача |
| `Assets/Scripts/Enemy/EnemyAggression.cs` | Агрессия/интерес |
| `Assets/Shaders/EchoReveal.shader` | Визуализация эха |
| `Assets/Scenes/SampleScene.unity` | Тестовая сцена |
| `Assets/InputSystem_Actions.inputactions` | Ввод |

---

*Документ сгенерирован автоматически по анализу кодовой базы. Обновлять при существенных изменениях.*
