// unity/Port/Assets/Port/Runtime/PortCameraRig.cs
//
// 把移植后的 Projection（render/projection.js）接到 Unity 相机：官方取景参数 → 透视相机。
// 坐标映射：模拟器世界 (x=列, y=行, z=高度) → Unity (x, z, y)（Unity 的 Y 轴朝上）。
// 官方相机主点一般在屏幕中心；`Projection` 给出 view.offsetX/offsetY（HUD 让位 / prep 缩放）时，
// 这里用投影矩阵的 m02/m12 做 off-axis 位移，保持相机画面与 `Proj.Project` 逐像素一致。
using System;
using System.Collections.Generic;
using Stronghold.Sim;
using UnityEngine;

namespace Stronghold.Port
{
    public static class PortCameraRig
    {
        /// <summary>模拟器世界坐标 → Unity 世界坐标。</summary>
        public static Vector3 WorldOf(double col, double row, double height = 0)
            => new Vector3((float)col, (float)height, (float)row);

        /// <summary>按 kind 取官方/拟合相机（1024×576 等任意视口）。</summary>
        public static ProjCamera ViewCamera(string kind, int width, int height)
            => Projection.PresetCamera(kind, width, height);

        /// <summary>带选项的取景（layout / rect / half / hud 等，见 `Projection.PresetCamera`）。</summary>
        public static ProjCamera ViewCamera(string kind, int width, int height, Dictionary<string, object> opts)
            => Projection.PresetCamera(kind, width, height, opts);

        /// <summary>把 ProjCamera 的 three.js 等价参数套到 Unity 相机上。</summary>
        static double Num(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is double x ? x : 0;

        public static Camera Apply(Camera cam, ProjCamera p, int width, int height)
        {
            var three = p.ThreeParams(width, height);
            cam.ResetProjectionMatrix();
            cam.orthographic = false;
            cam.fieldOfView = (float)(double)three["fov"];
            cam.aspect = width / (float)height;
            cam.nearClipPlane = (float)(double)three["near"];
            cam.farClipPlane = (float)(double)three["far"];

            var pos = (List<object>)three["position"];
            var up = (List<object>)three["up"];
            var tgt = (List<object>)three["target"];
            var posV = new Vector3((float)(double)pos[0], (float)(double)pos[2], (float)(double)pos[1]);
            var upV = new Vector3((float)(double)up[0], (float)(double)up[2], (float)(double)up[1]);
            var tgtV = new Vector3((float)(double)tgt[0], (float)(double)tgt[2], (float)(double)tgt[1]);
            cam.transform.position = posV;
            cam.transform.rotation = Quaternion.LookRotation(tgtV - posV, upV);
            // HUD 让出的主点位移（three 的 view.offsetX/offsetY）：改投影矩阵而不是挪相机
            if (three.TryGetValue("view", out var vv) && vv is Dictionary<string, object> view)
            {
                double ox = Num(view, "offsetX"), oy = Num(view, "offsetY");
                if (Math.Abs(ox) > 1e-9 || Math.Abs(oy) > 1e-9)
                {
                    var m = cam.projectionMatrix;
                    m.m02 += (float)(-2 * ox / Math.Max(1, width));
                    m.m12 += (float)(2 * oy / Math.Max(1, height));
                    cam.projectionMatrix = m;
                }
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.07f, 0.09f);
            return cam;
        }
    }
}
