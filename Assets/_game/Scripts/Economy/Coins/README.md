# Coins: task 3 integration

`CoinCollectionService` implements the shared `ICoinCollectionService` contract.
RunDirector registers one service before the first enemy spawns, using the
CoinDrops reference in Economy/RunServices. It owns the wave transition and waits
for CollectAll before rewards and before final victory. Runtime flow: ../README.md.

```csharp
// Once per run, before the first enemy can die:
var coins = serviceRoot.AddComponent<GameEconomy.CoinCollectionService>();
coins.Initialize(runDirector.Economy); // loads Economy/CoinDropSettings

// After ALL groups AND all surviving enemies in a wave have finished:
// Integration must first set its combat phase inactive and let outstanding
// Shooter.IsFiring work finish (including status ticks/secondary deaths).
var stage = StaticShooterStage.Instance;
yield return coins.CollectAll(new GameEconomy.CoinCollectionRequest(
    runDirector.Economy, stage.Weapon.Muzzle, stage.CollectionTarget));
// Only now open rewards, or end the run with victory for the final wave.
```

The service temporarily disables the Shooter input component during collection,
then restores its previous enabled state if the run is still active. Public
Shooter.TryFire calls and already running combat coroutines remain owned by the
integration phase gate above. No RunDirector/UI changes are included here.

Settings: `Resources/Economy/CoinDropSettings.asset`, editable in Inspector.
Weak = 1 x 1, Medium = 2 x 1, Strong = 3 x 2, Boss = 8 x 5.
Count and face value are independent per type. Hover height, diameter, scatter,
chain time budget, maximum hop duration, toss time and flight time are editable.
Do not mutate the shared asset at runtime.

Each death creates pending coin instances, with zero wallet mutation. DeathId
is deduplicated independently of the shard listener. Coins do not expire or
react to group changes. They use a native faceted gold disc with a contrasting
rim, rotate about Y, bob above the XZ floor and cast a soft procedural shadow.
They have no Collider, Rigidbody, Bullet or combat layer interaction. No external
art or new asset license is needed. Mesh/material are shared by all coins.

CollectAll is an IEnumerator; callers must yield/advance it to start the operation.
A second concurrent invocation waits for the same collection; it never fires or
awards again. Empty or stale-run requests finish immediately. Nonempty valid
requests require live Muzzle and CollectionTarget transforms. Collection keeps
updating independently of a particular waiter's lifetime while the service is
enabled. Cancel is explicit and idempotent; Ended/disable/destruction unbinds the
run and removes unarrived coins without awarding them. Initialize replaces the
previous scope. A new run needs a new Initialize call.

The first target is the farthest from the muzzle, then every hop chooses the
farthest remaining coin from the impact point (full 3D distance). Ties preserve
spawn order. Every impact adds a visible corner to the trail. The hero aims,
plays revolver recoil/flash and one shot sound; this never calls Shooter.TryFire,
constructs CombatProfile, consumes a chamber or executes a status tick.

Each struck coin tosses upward then follows an accelerating arc toward the LIVE
hero chest transform. Flights overlap. Value is credited exactly once on arrival,
not on ricochet contact. PendingCount includes airborne coins and IsCollecting
stays true through merge completion and until every arrival. Hop duration is min(maximum hop, budget/count),
without a minimum per coin: large piles stay near 2.4 + 0.3 + 0.65 seconds of
scaled game time. Multiple hops in one frame retain all coins and trail corners.
Pausing timeScale freezes animation and the waiter; no reward is skipped.

Validation: `CoinCollectionValidation.Run` in Unity batchmode. Tests four kinds,
retention, totals, route, collision absence, concurrent/repeated calls, 500 coins,
no combat drum consumption, cancellation, run end and replacement. Captures are
saved in `.utmp/Artifacts/coins-idle.png` and `coins-collection.png`.

Denomination affects visual diameter and shadow: value 1 = base, 2 = +15%,
5 = about +35%, 10 = +50%, 20 = +65%, 50 = +85%. Growth is logarithmic
and capped at +85%, so every supported denomination remains larger than the previous one.
This does not change scatter, collisions, flight timing or credited value.

CoinVisual uses sortingOrder = 80 - round(current world Z), matching the nearby
western props and enemies. It updates during hover and collection flight, so a
farther stone cannot draw above a nearer coin while nearer props still occlude it.


## Denominations and merging

Allowed face values: 1, 2, 5, 10, 20, 50. CoinDenominations.Maximum=50.
A custom DropRule.Value such as 111 splits into 50+50+10+1; total income remains
Count*Value. Default enemy drop values and the five-wave income of 399 are unchanged.

While more than MergeThreshold (default 5) unreserved floor coins exist,
CoinMergePlanner uses bounded subset sum (up to 50) to find an exact larger
allowed denomination. It prefers the largest reachable denomination and nearby
inputs. Recipes can contain more than two coins: 20+20+10 or 20+20+5+5 both make 50.
The same source cannot be used twice. 50 coins never merge into a larger value.
The threshold is a trigger, not a hard cap: six 50-value coins must remain six.
No splitting/repacking is used during merging and no rounding or bonus value exists.

CoinMergeSystem reserves disjoint groups, converges them over MergeMoveTime (0.22s),
raises their visual scale to 1.12, then shrinks/pulls them together over
MergeAbsorbTime (0.12s). Sources disappear, one exact-value replacement grows with
slight overshoot over MergeGrowTime (0.18s). Groups animate in parallel. New drops
can keep creating merge groups during combat. No inventory mutation occurs here.

CollectAll includes reserved merge inputs/results in PendingCount and waits for
all eligible merges/growth to settle before starting its ricochet shot. Concurrent
waiters join that same operation. During the ricochet itself merges do not reserve
new targets. PendingValue is the total uncredited value across floor coins, merge
groups/results and collection flights; use it for accounting, since instance count
now changes during merging. Cancel/Ended destroys every reserved or growing coin
and finishes waiters without crediting unarrived value. Pausing freezes all phases.

## Pickup motion

The first TossTime (default 0.3s) moves a struck coin strictly upward by TossHeight
(1.1 world units), keeping X/Z at the impact point. Only afterwards does the
accelerating flight toward the live CollectionTarget start, with FlightArcHeight
(0.35). CollectionSpinMultiplier=6 makes rotation continuous but much faster than
idle; the accumulator avoids an angle jump when the speed changes. All timing uses
scaled time. Hover and merge/flight sorting still follow current world Z.

Edit these fields and EnableMerging in Resources/Economy/CoinDropSettings.asset.
CoinMergingValidation.Run covers exact/non-greedy recipes, threshold, pause,
vertical-only toss, spin, merged collection/join, 50 cap, cancel/end and a 500-coin
stress pile. CoinCollectionValidation.Run keeps its original farthest-route and
non-merging stress fixture via a temporary settings clone with merging disabled.
RunEconomyIntegrationValidation.Run accounts by PendingValue, not drop instance count.
