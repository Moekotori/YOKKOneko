using System;
using Godot;
using YokkoNeko.Core.Skins;

namespace YokkoNeko.Gameplay;

// One transparent depth-buffered view per imported model, shared across visible notes.
internal sealed class NoteModelView : IDisposable
{
    public const int Size = 192;
    private readonly SubViewport viewport;
    private readonly Node3D pivot = new();
    private readonly Skeleton3D rig = new();
    private readonly SkinModel model;
    private readonly Texture2D texture;
    private readonly System.Collections.Generic.List<(StandardMaterial3D Material, ModelTexture Source, Texture2D?[] Frames)> maps = [];
    private double last = double.NaN;
    private Vector2 rotation;

    public NoteModelView(Node owner, SkinModel model, Func<int, Texture2D?> textureById)
    {
        this.model = model;
        viewport = new SubViewport
        {
            Size = new(Size, Size), TransparentBg = true, OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Once, HandleInputLocally = false
        };
        owner.AddChild(viewport);
        viewport.AddChild(new WorldEnvironment { Environment = new Godot.Environment
        {
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White, AmbientLightEnergy = .36f
        } });
        viewport.AddChild(pivot);
        pivot.AddChild(rig);
        for (int i = 0; i < model.Bones.Length; i++)
        {
            var bone = model.Bones[i];
            rig.AddBone("joint" + i);
            if (bone.Parent >= 0 && bone.Parent < i) rig.SetBoneParent(i, bone.Parent);
            rig.SetBoneRest(i, new Transform3D(Basis.FromEuler(V(bone.Rest, 3), EulerOrder.Zyx), V(bone.Rest, 0)));
            rig.ResetBonePose(i);
        }
        if (model.Bones.Length > 0) rig.AddBone("unbound");
        var mesh = new ArrayMesh();
        foreach (var part in model.Parts) Surface(mesh, part, textureById);
        var instance = new MeshInstance3D { Mesh = mesh };
        rig.AddChild(instance);
        if (model.Bones.Length > 0)
        {
            instance.Skeleton = instance.GetPathTo(rig);
            instance.Skin = rig.CreateSkinFromRestTransforms();
        }
        var box = mesh.GetAabb();
        float width = Math.Max(.001f, box.Size[(int)box.Size.MaxAxisIndex()]);
        rig.Position = -box.GetCenter();
        pivot.Scale = Vector3.One / width;
        viewport.AddChild(new Camera3D
        {
            Projection = Camera3D.ProjectionType.Orthogonal, Size = 1.12f,
            Position = new(0, 0, 3), Near = .01f, Far = 10, Current = true
        });
        viewport.AddChild(new DirectionalLight3D { RotationDegrees = new(-28, -30, 0), LightEnergy = 1.1f });
        viewport.AddChild(new DirectionalLight3D { RotationDegrees = new(25, 45, 0), LightEnergy = .55f });
        texture = viewport.GetTexture();
    }

    private static Vector3 V(float[] data, int i) => new(data[i], data[i + 1], data[i + 2]);

    private void Surface(ArrayMesh mesh, ModelPart part, Func<int, Texture2D?> textureById)
    {
        int count = part.Indices.Length / 2;
        var points = new Vector3[count];
        var normals = new Vector3[count];
        var uv = new Vector2[count];
        int[] joints = model.Bones.Length == 0 ? [] : new int[4 * count];
        float[] weights = new float[joints.Length];
        for (int i = 0; i < count; i++)
        {
            int vertex = part.Indices[i * 2] * 6, normal = part.Indices[i * 2 + 1];
            points[i] = V(part.Vertices, vertex);
            uv[i] = new(part.Vertices[vertex + 3], part.Vertices[vertex + 4]);
            if (normal >= 0) normals[i] = V(part.Normals, 3 * normal).Normalized();
            if (joints.Length == 0) continue;
            int bone = (int)part.Vertices[vertex + 5];
            joints[i * 4] = (uint)bone < model.Bones.Length ? bone : model.Bones.Length;
            weights[i * 4] = 1;
        }
        for (int i = 0; i < count; i += 3)
        {
            var normal = (points[i + 1] - points[i]).Cross(points[i + 2] - points[i]).Normalized();
            for (int j = i; j < i + 3; j++)
                if (normals[j] == Vector3.Zero) normals[j] = normal;
            // Godot considers clockwise triangles front-facing.
            if (normal.Dot(normals[i]) <= 0) continue;
            (points[i], points[i + 1]) = (points[i + 1], points[i]);
            (normals[i], normals[i + 1]) = (normals[i + 1], normals[i]);
            (uv[i], uv[i + 1]) = (uv[i + 1], uv[i]);
            if (joints.Length > 0) (joints[4 * i], joints[4 * i + 4]) = (joints[4 * i + 4], joints[4 * i]);
        }
        using var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = points;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        if (joints.Length > 0)
        {
            arrays[(int)Mesh.ArrayType.Bones] = joints;
            arrays[(int)Mesh.ArrayType.Weights] = weights;
        }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        var c = part.Diffuse;
        var material = new StandardMaterial3D
        {
            AlbedoColor = new(c[0], c[1], c[2], c[3]),
            AlbedoTexture = part.Texture is { } source ? textureById(source.Images[0]) : null,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass
        };
        if (part.Texture is { Sequence: not null } animation)
            maps.Add((material, animation, Array.ConvertAll(animation.Images, id => textureById(id))));
        mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, material);
    }

    private static Vector3 Sample(float[] keys, float frame)
    {
        if (keys.Length == 0) return Vector3.Zero;
        if (frame <= keys[0]) return V(keys, 1);
        int lo = 0, hi = keys.Length / 4;
        while (lo + 1 < hi)
        {
            int mid = (lo + hi) / 2;
            if (frame < keys[mid * 4]) hi = mid; else lo = mid;
        }
        int i = 4 * lo;
        return i + 4 >= keys.Length ? V(keys, i + 1) :
            V(keys, i + 1).Lerp(V(keys, i + 5), (frame - keys[i]) / Math.Max(.0001f, keys[i + 4] - keys[i]));
    }

    public Texture2D Frame(double time, float x, float y)
    {
        if (rotation == new Vector2(x, y) && (last == time || maps.Count == 0 && model.Duration <= 0 && !double.IsNaN(last))) return texture;
        rotation = new(x, y);
        pivot.RotationDegrees = new(x, y, 0);
        last = time;
        foreach (var (material, map, frames) in maps)
        {
            int index = map.Sequence!.Cell(time, true);
            material.AlbedoTexture = frames[index];
            material.Uv1Offset = new(map.X[index] + (float)(time * map.SpeedX % 1),
                map.Y[index] + (float)(time * map.SpeedY % 1), 0);
        }
        if (model.Duration > 0)
        {
            float frame = (float)(time * 30 % model.Duration);
            for (int i = 0; i < model.Bones.Length; i++)
            {
                var bone = model.Bones[i];
                var rest = rig.GetBoneRest(i);
                rig.SetBonePosePosition(i, rest * Sample(bone.Translation, frame));
                rig.SetBonePoseRotation(i, (rest.Basis * Basis.FromEuler(Sample(bone.Rotation, frame), EulerOrder.Zyx)).GetRotationQuaternion());
            }
        }
        viewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
        return texture;
    }

    public void Dispose()
    {
        if (GodotObject.IsInstanceValid(viewport)) viewport.QueueFree();
    }
}
