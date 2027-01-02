using UnityEngine;
using UnityEngine.SceneManagement;
using ConchTrajectory.Core;

namespace ConchTrajectory;

internal static class Geometry
{
    internal static V Core(this Vector2 point) => new V(point.x, point.y);
    internal static Vector2 Unity(this V point) => new Vector2(point.X, point.Y);
}

internal sealed class Terrain : ITerrain
{
    private readonly RaycastHit2D[] hits = new RaycastHit2D[24];
    private PhysicsScene2D scene;
    private ContactFilter2D physical, sensor, messages;
    private Collider2D source = null!;
    private Vector2 size, half;
    private float angle;
    private bool circle;
    private Collider2D? previousCollider;
    private Vector2 previousNormal;
    private bool checkStay, repeatedFace, preview;
    private string? waterTag;
    private Vector2[]? blade;
    private int bladeLayer;

    internal void Release()
    {
        source = null!;
        previousCollider = null;
        System.Array.Clear(inside, 0, inside.Length);
        checkStay = false;
    }

    public void Bind(Collider2D collider, int mask, Collider2D? previous, Vector2 normal,
        bool cutter = false, PhysicsScene2D? previewScene = null, string? water = null)
    {
        source = collider;
        previousCollider = previous;
        previousNormal = normal;
        checkStay = previous;
        preview = previewScene.HasValue;
        scene = previewScene ?? collider.gameObject.scene.GetPhysicsScene2D();
        waterTag = cutter ? water : null;
        if (cutter && blade == null)
        {
            // Cache local vertices, never the pooled object. The damage trigger
            // rotates independently of the square terrain collider.
            var polygon = collider.GetComponentInChildren<PolygonCollider2D>(true);
            blade = polygon ? polygon.points : System.Array.Empty<Vector2>();
            bladeLayer = polygon ? polygon.gameObject.layer : collider.gameObject.layer;
        }
        physical = new ContactFilter2D { useTriggers = false };
        physical.SetLayerMask(mask);
        sensor = physical;
        sensor.useTriggers = Physics2D.queriesHitTriggers;
        messages = new ContactFilter2D { useTriggers = true };
        messages.SetLayerMask(1 << 15); // the enemy-message layer on this game build
        circle = collider is CircleCollider2D;
        angle = 0;
        size = preview ? default : collider.bounds.size;
        half = size * .5f;
        if (collider is BoxCollider2D box && box.edgeRadius == 0)
        {
            var scale = box.transform.lossyScale;
            size = Vector2.Scale(box.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            angle = box.transform.eulerAngles.z;
            if (preview) half = size * .5f;
        }
    }

    // A prefab is only a geometry descriptor. It is not registered in the live
    // physics scene, so per-instance collision pair queries do not apply.
    private bool Ignored(Collider2D other) => !preview && Physics2D.GetIgnoreCollision(source, other);

    public bool Sweep(V from, V unit, float speed, float step, float range, out Contact contact)
    {
        contact = default;
        var origin = from.Unity();
        var direction = unit.Unity();
        float skin = Physics2D.defaultContactOffset;
        // A new query during the last pre-contact frame can already overlap
        // the terrain's skin. In that case only, cast from just behind the body.
        float rewind = !checkStay && !Physics2D.queriesStartInColliders &&
            scene.OverlapBox(origin, size, angle, physical.layerMask) ? skin * 4f : 0;
        var castFrom = origin - direction * rewind;
        int count = circle
            ? scene.CircleCast(castFrom, size.x * .5f, direction, range + rewind, physical, hits)
            : scene.BoxCast(castFrom, size, angle, direction, range + rewind, physical, hits);
        float best = float.PositiveInfinity;
        RaycastHit2D first = default;
        var ownBody = source.attachedRigidbody;
        for (int i = 0; i < count; i++)
        {
            var hit = hits[i];
            if (hit.distance - rewind >= best || hit.distance < 0 || Vector2.Dot(hit.normal, direction) > -.001f) continue;
            var other = hit.collider;
            if (!other || other == source || (ownBody && other.attachedRigidbody == ownBody) ||
                Ignored(other) ||
                Physics2D.GetIgnoreLayerCollision(source.gameObject.layer, other.gameObject.layer)) continue;
            first = hit;
            best = hit.distance - rewind;
        }
        float stride = speed * step;
        // A touching pair can still receive OnCollisionStay2D on the first step away
        // from a wall. Its short probes sometimes detect a second face before the cast.
        if (checkStay && stride <= range && best > stride)
        {
            checkStay = false;
            bool sliding = previousCollider && Mathf.Abs(Vector2.Dot(previousNormal, direction)) < .001f;
            // While a body slides, Stay keeps probing. The same normal is
            // suppressed, but a neighbouring edge can redirect the projectile.
            int maxSteps = sliding ? Mathf.Min(96, Mathf.FloorToInt(Mathf.Min(best, range) / stride)) : 1;
            for (int k = 1; k <= maxSteps && stride * k < best; ++k)
            {
                var next = origin + direction * (stride * k);
                repeatedFace = false;
                var followUp = ReadSides(next, direction);
                if (followUp != Side.None)
                {
                    checkStay = true;
                    contact = new Contact(next.Core(), stride * k, step * k, followUp,
                        sliding ? previousNormal.Core() : default);
                    return true;
                }
                if (sliding && !repeatedFace)
                {
                    previousCollider = null;
                    contact = new Contact(next.Core(), stride * k, step * k, Side.None, detached: true);
                    return true;
                }
            }
        }
        float impactCos = Mathf.Max(.05f, -Vector2.Dot(direction, first.normal));
        // The CCD callback is deferred near an exact step boundary. Measured with
        // sub-millimetre offsets on both sides of the threshold in Unity 6000.0.50f1.
        float tolerance = skin * .125f / impactCos;
        float elapsed = float.IsPositiveInfinity(best) ? float.PositiveInfinity :
            (1 + Mathf.FloorToInt(Mathf.Max(0, best + tolerance) / stride)) * step;
        float projected = elapsed * speed;
        if (waterTag != null && Splash(origin, direction, Mathf.Min(range, best), stride, step, out contact))
            return true;
        bool roofOnContact = false;
        if (direction.y > 0 && FindCeilingMessage(origin, direction, Mathf.Min(range, projected + .001f), stride, step, out contact))
        {
            if (contact.Seconds < elapsed - .00001f)
            {
                checkStay = false;
                previousCollider = null;
                return true;
            }
            // An overlapping roof may fire on the same tick as a wall callback.
            roofOnContact = true;
        }
        if (float.IsPositiveInfinity(best))
            return TryGraze(origin, direction, stride, step, range, skin, out contact);
        // The cast stops at the impact, while the real continuous body finishes the fixed
        // step along the wall. In 1.0.30000 the resting gap exceeds the cast gap by one
        // Physics2D.defaultContactOffset. A second face can stop the slide at a corner.
        Vector2 rest = origin + direction * projected;
        Project(first, direction, projected + rewind, skin, ref rest);
        var at = origin + direction * best + first.normal * skin;
        bool twoBodies = ResolveManifold(at, direction, first, count, projected-best, skin, ref rest);
        if (!twoBodies && !ResolveWedge(at, direction, first, skin, ref rest))
            twoBodies = ClampSlide(at, first.normal, skin, ref rest, first.collider);
        repeatedFace = false;
        Side axes = ReadSides(rest, direction);
        int events = 0;
        if (twoBodies && axes != Side.None)
        {
            // A second collision pair can invoke CheckCollision again after
            // the first event has already changed the active flight state.
            var next = direction;
            if ((axes & Side.Wall) != 0) next.x = -next.x;
            if ((axes & Side.FloorOrRoof) != 0) next.y = -next.y;
            var extra = ReadSides(rest, next);
            events = Contact.CountEvents(axes) + Contact.CountEvents(extra);
            axes ^= extra;
        }
        if (roofOnContact && events > 0 && (axes & Side.FloorOrRoof) == 0) ++events;
        if (roofOnContact) axes |= Side.FloorOrRoof;
        // A glancing blow can carry the body past a short ledge before CheckCollision
        // runs. With no face in probe range, the FSM keeps its current direction.
        bool passed = false;
        if (axes == Side.None && events == 0 && !repeatedFace)
        {
            var support = scene.OverlapBox(rest, size, angle, physical.layerMask);
            passed = !support;
            if (support && support == first.collider && support is BoxCollider2D && !StillInside(support, rest) &&
                projected + stride <= range)
            {
                // The centre has crossed a short lip, yet the two contact skins
                // still touch. The next solver tick retains the old tangent.
                var tangent = direction - first.normal * Vector2.Dot(direction, first.normal);
                var beyond = rest + tangent * stride;
                ClampSlide(rest, first.normal, skin, ref beyond);
                rest = beyond;
                elapsed += step;
                axes = ReadSides(rest, direction);
                passed = axes == Side.None;
            }
        }
        checkStay = !passed;
        if (passed) previousCollider = null;
        contact = new Contact(rest.Core(), Mathf.Max(0, best), elapsed, axes, first.normal.Core(), passed, events);
        return true;
    }

    private readonly RaycastHit2D[] triggers = new RaycastHit2D[16];
    private readonly Collider2D[] inside = new Collider2D[8];

    // Two shapes can register a discrete contact inside their combined contact
    // offsets even when the exact continuous sweep passes just outside a vertex.
    // Only accept a near-tangent pass with a real corner within the combined
    // offset at a physics tick, followed by an actual short probe on the next.
    private bool TryGraze(Vector2 origin, Vector2 direction, float stride, float step,
        float range, float skin, out Contact contact)
    {
        contact = default;
        if (circle || range < 2*stride || Mathf.Abs(Mathf.DeltaAngle(angle, 0)) > .001f) return false;
        int count = scene.BoxCast(origin, size + Vector2.one * (3 * skin), angle, direction, range, physical, hits);
        for (int i = 0; i < count; ++i)
        {
            var h = hits[i];
            int ticks = Mathf.Max(1, Mathf.CeilToInt(h.distance / stride));
            float distance = (ticks+1) * stride;
            if (distance > range) continue;
            var other = h.collider;
            if (!other || other == source || other == previousCollider || Ignored(other) ||
                Physics2D.GetIgnoreLayerCollision(source.gameObject.layer, other.gameObject.layer)) continue;
            var near = origin + direction * (ticks * stride);
            for (int k = 0; k < 4; ++k)
            {
                var corner = near + new Vector2((k & 1) == 0 ? half.x : -half.x, (k & 2) == 0 ? half.y : -half.y);
                Vector2 delta = corner - other.ClosestPoint(corner);
                if (delta.sqrMagnitude < .0000001f || delta.sqrMagnitude > 4 * skin * skin) continue;
                var normal = delta.normalized;
                if (Mathf.Abs(Vector2.Dot(direction, normal)) > .12f) continue;
                var at = origin + direction * distance;
                var side = ReadSides(at, direction);
                if (side == Side.None) continue;
                contact = new Contact(at.Core(), distance, (ticks+1)*step, side, normal.Core());
                checkStay = true;
                return true;
            }
        }
        return false;
    }

    // The player's Control FSM has a separate SPLASH terminal on layer 25.
    private bool Splash(Vector2 start, Vector2 direction, float distance, float stride, float step, out Contact contact)
    {
        contact = default;
        var water = new ContactFilter2D { useTriggers = true };
        water.SetLayerMask(1 << 25);
        // Both the centre box and the tip can enter water. Enclose the blade
        // in its current orientation, mirroring the sprite for leftward shots.
        // This preserves the support point against horizontal water surfaces.
        Vector2 min = -half, max = half;
        Vector2 up = direction.x > 0 ? new Vector2(-direction.y, direction.x) : new Vector2(direction.y, -direction.x);
        if (blade != null && !Physics2D.GetIgnoreLayerCollision(bladeLayer, 25))
        {
            foreach (var point in blade)
            {
                var corner = direction * point.x + up * point.y;
                min = Vector2.Min(min, corner);
                max = Vector2.Max(max, corner);
            }
        }
        int count = scene.BoxCast(start + (min + max) * .5f, max - min, 0, direction, distance, water, triggers);
        for (int i = 0; i < count; i++)
        {
            var trigger = triggers[i].collider;
            if (!trigger || !trigger.isTrigger || Ignored(trigger) ||
                (Physics2D.GetIgnoreLayerCollision(source.gameObject.layer, trigger.gameObject.layer) &&
                 Physics2D.GetIgnoreLayerCollision(bladeLayer, trigger.gameObject.layer)) ||
                (!string.IsNullOrEmpty(waterTag) && !trigger.CompareTag(waterTag))) continue;
            float d = Mathf.Min(distance, Mathf.Max(1, Mathf.CeilToInt(triggers[i].distance / stride)) * stride);
            contact = new Contact((start + d * direction).Core(), triggers[i].distance,
                step * Mathf.Max(1, d / stride), Side.None, terminal: true);
            return true;
        }
        return false;
    }

    private bool IsCeiling(Collider2D col)
    {
        if (!col || !col.isTrigger || !col.TryGetComponent<SendEnemyMessageTrigger>(out var trigger) ||
            trigger.eventName != "ROOF" || !trigger.isActiveAndEnabled || Ignored(col)) return false;
        int own = source.gameObject.layer, other = col.gameObject.layer;
        if (((col.excludeLayers.value & (1 << own)) | (source.excludeLayers.value & (1 << other))) != 0) return false;
        return !Physics2D.GetIgnoreLayerCollision(own, other) || (col.includeLayers.value & (1 << own)) != 0 ||
            (source.includeLayers.value & (1 << other)) != 0;
    }

    private bool StillInside(Collider2D col, Vector2 center)
    {
        // Crossing a thin corner can enter and exit a trigger before its first Stay.
        var bounds = col.bounds;
        return Mathf.Abs(center.x - bounds.center.x) <= half.x + bounds.extents.x &&
               Mathf.Abs(center.y - bounds.center.y) <= half.y + bounds.extents.y;
    }

    private bool FindCeilingMessage(Vector2 origin, Vector2 direction, float limit, float stride, float step, out Contact result)
    {
        result = default;
        if (limit < stride) return false;
        // This game does not return shapes containing the cast origin. A refresh
        // between trigger Enter and Stay must still keep the next ROOF event.
        int overlaps = scene.OverlapBox(origin, size, angle, messages, inside);
        for (int i = 0; i < overlaps; i++)
        {
            var other = inside[i];
            inside[i] = null!;
            if (!IsCeiling(other) || !StillInside(other, origin + direction * stride)) continue;
            result = new Contact((origin + direction * stride).Core(), stride, step, Side.FloorOrRoof);
            return true;
        }
        int n = scene.BoxCast(origin, size, angle, direction, limit, messages, triggers);
        for (int i = 0; i < n; i++)
        {
            var h = triggers[i];
            if (!IsCeiling(h.collider)) continue;
            // OnTriggerStay2D first sends ROOF one physics tick after the overlap starts.
            int ticks = Mathf.Max(0, Mathf.CeilToInt(h.distance / stride - .00001f)) + 1;
            float travel = ticks * stride;
            if (travel > limit || !StillInside(h.collider, origin + direction * travel)) continue;
            result = new Contact((origin + direction * travel).Core(), travel, ticks * step, Side.FloorOrRoof);
            return true;
        }
        return false;
    }

    // Two different colliders can already be touching at the instant CCD stops
    // the body. Solve both velocity constraints from the incoming velocity,
    // rather than treating the second contact as a later collision on the slide.
    private bool ResolveManifold(Vector2 at, Vector2 direction, RaycastHit2D first, int count,
        float remaining, float skin, ref Vector2 rest)
    {
        if (count < 2 || remaining <= .0001f) return false;
        var slide = rest - at;
        var body = source.attachedRigidbody;
        for (int i = 0; i < count; ++i)
        {
            var second = hits[i];
            var normal = second.normal;
            float alignment = Vector2.Dot(first.normal, normal);
            if (alignment <= .1f || alignment > .999f || Vector2.Dot(slide, normal) >= -.00001f) continue;
            float approach = -Vector2.Dot(direction, normal);
            if (approach <= .001f || second.distance < first.distance ||
                (second.distance-first.distance)*approach > 1.5f*skin) continue;
            var other = second.collider;
            if (!other || other == first.collider || other == source || (body && body == other.attachedRigidbody) ||
                Ignored(other) ||
                Physics2D.GetIgnoreLayerCollision(source.gameObject.layer, other.gameObject.layer)) continue;
            var tangent = direction + normal * approach;
            rest = Vector2.Dot(tangent, first.normal) >= -.00001f ? at + tangent * remaining : at;
            return true;
        }
        return false;
    }

    // A concave vertex can admit two distinct face normals in one fixed step.
    // The shape cast only reports one hit for the polygon. Confirm both faces
    // from the leading box corner before constraining the slide against both.
    private bool ResolveWedge(Vector2 at, Vector2 direction, RaycastHit2D first, float skin, ref Vector2 rest)
    {
        if (circle || Mathf.Abs(first.normal.x * first.normal.y) < .05f ||
            (rest-at).sqrMagnitude < skin*skin) return false;
        var across = direction.x < 0 ? Vector2.left : Vector2.right;
        var vertical = direction.y < 0 ? Vector2.down : Vector2.up;
        Vector2 corner = at + across * half.x + vertical * half.y;
        var a = scene.Raycast(corner, across, skin * 4, physical);
        var b = scene.Raycast(corner, vertical, skin * 4, physical);
        if (!a || !b || a.collider != first.collider || b.collider != first.collider) return false;
        Vector2 n = a.normal, m = b.normal;
        float det = n.x * m.y - n.y * m.x;
        if (Mathf.Abs(det) < .12f || Vector2.Dot(n, direction) >= 0 || Vector2.Dot(m, direction) >= 0) return false;
        float target = skin * 1.5f;
        float u = target - Vector2.Dot(corner-a.point,n);
        float v = target - Vector2.Dot(corner-b.point,m);
        var correction = new Vector2(u*m.y - v*n.y, v*n.x - u*m.x) / det;
        if (correction.sqrMagnitude > 4*skin*skin) return false;
        rest = at + correction;
        return true;
    }

    private bool ClampSlide(Vector2 at, Vector2 face, float skin, ref Vector2 rest, Collider2D? first = null)
    {
        // Only the residual tangent can hit a second surface. The original diagonal
        // can point through a shielding wall or miss the second edge of a chain.
        Vector2 slide = rest - at;
        float length = slide.magnitude;
        if (length < .0001f) return false;
        Vector2 dir = slide / length;
        float pad = skin * 2f;
        int count = scene.BoxCast(at - dir * pad, size, angle, dir, length + pad, physical, hits);
        for (int i = 0; i < count; i++)
        {
            var h = hits[i];
            if (Vector2.Dot(h.normal, face) > .98f || Vector2.Dot(h.normal, dir) > -.001f) continue;
            var other = h.collider;
            if (!other || other == source || Ignored(other) ||
                Physics2D.GetIgnoreLayerCollision(source.gameObject.layer, other.gameObject.layer)) continue;
            Project(h, dir, length + pad, skin, ref rest);
            // Keep both contact clearances when projection onto the second
            // surface would push the box through the first one.
            float depth = Vector2.Dot(rest - at, face);
            float cosine = Vector2.Dot(face, h.normal);
            if (depth < 0 && Mathf.Abs(cosine) < .98f)
                rest -= (face - h.normal * cosine) * (depth / (1-cosine*cosine));
            return first && first != other;
        }
        return false;
    }

    private static void Project(RaycastHit2D hit, Vector2 direction, float travel, float skin, ref Vector2 rest)
    {
        float into = -Vector2.Dot(hit.normal, direction);
        rest += hit.normal * (Mathf.Max(0, travel - hit.distance) * into + skin);
    }

    private Side ReadSides(Vector2 center, Vector2 dir)
    {
        // CheckCollision tests the vertical face before the horizontal one. The first
        // hit on each face wins, except for the same collider and normal as the last event.
        bool up = dir.y > 0, right = dir.x > 0;
        Vector2 v = up ? Vector2.up : Vector2.down;
        Vector2 h = right ? Vector2.right : Vector2.left;
        var first = Probe(center + v * half.y, v, Vector2.right * (up ? half.x : -half.x));
        var second = Probe(center + h * half.x, h, Vector2.up * (right ? -half.y : half.y));
        return (first ? Side.FloorOrRoof : Side.None) | (second ? Side.Wall : Side.None);
    }

    private bool Probe(Vector2 middle, Vector2 normal, Vector2 increment)
    {
        for (int i = -1; i <= 1; i++)
        {
            var hit = scene.Raycast(middle + increment * i, normal, ConchProjectileCollision.RAYCAST_LENGTH, sensor);
            var collider = hit.collider;
            if (!collider) continue;
            if (collider == previousCollider && hit.normal == previousNormal)
            {
                repeatedFace = true;
                continue;
            }
            previousCollider = collider;
            previousNormal = hit.normal;
            return true;
        }
        return false;
    }
}
