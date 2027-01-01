namespace YokkoNeko.Core.Skins;

// MilkShape ASCII data, shared by all lanes using the same mesh/material/bone triplet.
// Vertex stride is x,y,z,u,v,bone. Triangle indices alternate position and normal.
public sealed record SkinModel(ModelPart[] Parts, ModelBone[] Bones, float Duration);
public sealed record ModelPart(float[] Vertices, float[] Normals, int[] Indices, ModelTexture? Texture, float[] Diffuse);
public sealed record ModelTexture(int[] Images, AtlasAnimation? Sequence, float[] X, float[] Y, float SpeedX, float SpeedY);
public sealed record ModelBone(int Parent, float[] Rest, float[] Translation, float[] Rotation);
