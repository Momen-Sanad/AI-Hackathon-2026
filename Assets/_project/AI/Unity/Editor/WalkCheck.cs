using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using static Thoth.AI.Game.Editor.PlayModeCheck;

namespace Thoth.AI.Game.Editor
{
    /// <summary>
    /// The nine walk about a crowded village for a minute, always to the same places, and every step is measured: what they
    /// walk on, how near they come to each other, and how smoothly they get there.
    /// Unity -batchmode -executeMethod Thoth.AI.Game.Editor.WalkCheck.Run
    /// </summary>
    internal static class WalkCheck
    {
        public static void Run() => Begin("walk", VillageMenu.ScenePath);

        private const float Seconds = 60, Waits = 1.2f, Touching = 0.5f, TooNear = 0.75f;
        private static readonly Vector2[] Places =
        {
            new(3, 0.6f), new(-0.5f, -9.5f), new(9.2f, -1.1f), new(-3.2f, 9), new(-6.8f, 3), new(1.7f, 4.6f), new(6.6f, -2.9f), new(-26, 3.4f),
            new(-0.6f, 3.9f), new(3.4f, -2.4f), new(-12.9f, -1.9f), new(3.4f, 6.6f), new(-2.2f, -9.2f), new(-15.5f, -8.4f), new(2, -8.6f), new(-6.2f, -2.4f)
        };

        private sealed class Walker
        {
            public VillagerBody Body;
            public int Number, Trips, Turns;
            public float WaitsUntil, Setsoff, Still, Longest;
            public Vector3 Last, Way, From;
        }

        public static IEnumerator Check()
        {
            yield return Wait(2.5f);
            var world = AIWorld.Instance;
            var life = world.Residents.Life;
            var ground = AIData.LoadGround();
            ground.Add(AIData.LoadLife());
            // The bodies only do what they are told here.
            world.Residents.enabled = false;
            var walkers = world.Residents.People.Select((person, i) => new Walker { Body = world.Residents.BodyOf(person.Id).GetComponent<VillagerBody>(), Number = i }).ToList();
            var others = Object.FindObjectsByType<VillagerBody>(FindObjectsSortMode.None).Where(body => walkers.All(walker => walker.Body != body)).ToList();
            // Somebody stands where all the lanes meet, as a player does.
            if (NavMesh.SamplePosition(new Vector3(0.4f, 0, -2.6f), out var middle, 3, NavMesh.AllAreas))
                world.Player.GetComponent<NavMeshAgent>().Warp(middle.position);
            foreach (var walker in walkers)
                walker.Last = walker.Body.transform.position;

            var walkedOn = new Dictionary<Ground, float>();
            var near = new Dictionary<(Transform, Transform), float>();
            float metres = 0, straight = 0, touching = 0, tooNear = 0, walking = 0, worstFrame = 0, water = 0, slowAlone = 0, slowBeside = 0, wants = 0, waits = 0, turned = 0;
            int trips = 0, meetings = 0, through = 0, stuck = 0, frames = 0, jerks = 0;
            float began = Time.time;
            while (Time.time < began + Seconds)
            {
                yield return null;
                frames++;
                worstFrame = Mathf.Max(worstFrame, Time.unscaledDeltaTime);
                foreach (var walker in walkers)
                {
                    var body = walker.Body;
                    var place = body.transform.position;
                    if (!body.IsWalking)
                    {
                        if (walker.Setsoff > 0)
                        {
                            walker.Setsoff = 0;
                            walker.Trips++;
                            trips++;
                            straight += Flat(place - walker.From).magnitude;
                            walker.WaitsUntil = Time.time + Waits;
                        }
                        if (Time.time > walker.WaitsUntil)
                        {
                            var goal = Places[(walker.Number * 5 + walker.Trips * 7 + walker.Turns++) % Places.Length];
                            walker.From = place;
                            walker.Setsoff = Time.time;
                            walker.Still = 0;
                            body.WalkTo(new Vector3(goal.x, place.y, goal.y), 0);
                        }
                    }
                    var step = Flat(place - walker.Last);
                    walker.Last = place;
                    if (!body.IsWalking || step.magnitude > 0.5f)
                        continue;
                    walking += Time.deltaTime;
                    metres += step.magnitude;
                    float speed = step.magnitude / Mathf.Max(Time.deltaTime, 0.0001f);
                    bool isAlone = walkers.All(item => item == walker || Flat(item.Body.transform.position - place).magnitude > 2.5f);
                    wants += body.Sense.Wants * Time.deltaTime;
                    waits += body.Sense.GivesWay ? Time.deltaTime : 0;
                    turned += Vector3.Angle(body.Facing, body.Sense.Onward) > 40 ? Time.deltaTime : 0;
                    if (speed < 0.8f)
                        (isAlone ? ref slowAlone : ref slowBeside) += Time.deltaTime;
                    if (speed < 0.12f)
                        walker.Still += Time.deltaTime;
                    else
                    {
                        if (walker.Still > 2.5f)
                            stuck++;
                        walker.Longest = Mathf.Max(walker.Longest, walker.Still);
                        walker.Still = 0;
                        if (walker.Way != Vector3.zero && speed > 0.5f && Vector3.Angle(walker.Way, step) > 1200 * Time.deltaTime + 8)
                            jerks++;
                        walker.Way = step;
                    }
                    var spot = new Spot(place.x, place.z);
                    var kind = ground.Covers(spot) ? ground.At(spot) : Ground.Sand;
                    if (kind == Ground.Blocked && place.x is > -17 and < -6 && place.z is > -3 and < 7)
                        water += step.magnitude;
                    walkedOn[kind] = walkedOn.GetValueOrDefault(kind) + step.magnitude;

                    foreach (var other in walkers.Where(item => item.Number > walker.Number || !item.Body.IsWalking).Select(item => item.Body.transform)
                        .Concat(others.Select(item => item.transform)).Append(world.Player))
                    {
                        if (other == body.transform)
                            continue;
                        float far = Flat(other.position - place).magnitude;
                        var pair = (body.transform, other);
                        if (far < Touching)
                            touching += Time.deltaTime;
                        if (far < TooNear)
                            tooNear += Time.deltaTime;
                        if (far > 2 && near.Remove(pair, out float least))
                        {
                            meetings++;
                            through += least < 0.3f ? 1 : 0;
                        }
                        else if (far < 1.6f)
                            near[pair] = Mathf.Min(near.GetValueOrDefault(pair, 9), far);
                    }
                }
                if (Time.time > began + Seconds / 2 && !pictured)
                {
                    pictured = true;
                    yield return Capture("crowd");
                }
            }
            pictured = false;
            float Share(params Ground[] kinds) => kinds.Sum(kind => walkedOn.GetValueOrDefault(kind)) / metres;
            Log($"   {trips} ways, {metres:0} m in {walking:0} s of walking: {metres / walking:0.00} m/s; {metres / Mathf.Max(1, straight):0.00} m for each metre in a straight line");
            Log($"   slower than 0.8 m/s: {slowAlone:0} s alone, {slowBeside:0} s beside others; they mean to go {wants / walking:0.00} m/s, give way for {waits:0} s, and look elsewhere for {turned:0} s");
            Log($"   on lanes and stone {Share(Ground.Lane, Ground.Floor):P0}, sand {Share(Ground.Sand):P0}, shore {Share(Ground.Shore):P0}, rugs {Share(Ground.Rug):P1}, crops {Share(Ground.Crops):P1}, things {Share(Ground.Thing):P1}, off the map {Share(Ground.Blocked):P1}, in the lake {water:0.0} m");
            Log($"   {meetings} meetings, {through} right through each other; {tooNear:0.0} s nearer than {TooNear} m, {touching:0.0} s touching");
            Log($"   {stuck} times stuck, {walkers.Max(walker => walker.Longest):0.0} s the longest; {jerks} jerks in {frames} frames; {frames / Seconds:0} frames each second, the longest {1000 * worstFrame:0} ms");
            Require(life != null && trips > 20, $"{trips} ways in a minute");
            Require(water < 0.5f, "nobody walks on the water");
            Require(Share(Ground.Rug, Ground.Crops, Ground.Thing) < 0.04f, "goods, crops and jars are walked around");
            Require(through == 0 && touching < 1.5f, "nobody walks through anybody");
            Require(stuck <= 1, "nobody is stuck");
        }

        private static bool pictured;
        private static Vector3 Flat(Vector3 way) => Vector3.ProjectOnPlane(way, Vector3.up);
    }
}
