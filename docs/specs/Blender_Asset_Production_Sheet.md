# Blender → Unity 资产制作任务单（Production Sheet v2.1）

> 视觉方向：**风格化低多边形 + 柔和手绘微光（Stylized Low-Poly / Pastel Glow）**  
> 源文件根目录：`E:\Uni-Emo-Reg_Sys\blender_assets\`  
> Unity 导入目录：`E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Art\BlenderImported\`

---

## 1. 制作优先级清单与 `ArtCatalog` 槽位契约

| 优先级 | 资产名称 | Blender 源文件 → 导出文件 | `ArtCatalog` 槽位 ID | 尺寸与枢轴规范 | 结构 / 骨骼 / 材质预算 |
|---|---|---|---|---|---|
| **P0** | **林间花精灵**（核心引导伙伴） | `characters/flower_fairy.blend`<br>→ `Characters/SK_FlowerFairy.fbx` | `companion.flower_fairy` | 高 **0.65m–0.75m**；Pivot 在**身体质心**；正面朝 Blender `-Y`（Unity `+Z`） | 3k–8k Tris；骨骼/子物体命名严格包含 `Wing_L`、`Wing_R`（轴心位于背脊连接处，用于呼吸引导羽翼开合）；材质槽：`M_Fairy_Body`、`M_Fairy_PetalDress`、`M_Fairy_WingGlow`（自发光） |
| **P0** | **微光种子 / 星粒** | `props/glow_mote.blend`<br>→ `Props/SM_GlowMote.fbx` | `prop.glow_mote` | 直径 **0.35m**；Pivot 在中心 | 300–800 Tris；花蕾水晶造型 + `M_GlowMote_Core` 自发光槽 |
| **P0** | **记忆花灯** | `props/memory_lantern.blend`<br>→ `Props/SM_MemoryLantern.fbx` | `prop.memory_lantern` | 高 **1.9m–2.2m**；Pivot 在**底面中心** | 1k–2.5k Tris；木石灯柱 + 镂空灯罩 + 独立 `M_Lantern_Emissive` 材质槽 |
| **P0** | **回声灯柱**（S2 萤火幽谷） | `props/echo_pillar.blend`<br>→ `Props/SM_EchoPillar.fbx` | `prop.echo_pillar` | 高 **2.4m**；Pivot 在**底面中心** | 1k–2.5k Tris；东方诗意低模符文石柱 + 顶部悬浮发光核 |
| **P0** | **静心观景石台** | `props/scenic_stone.blend`<br>→ `Props/SM_ScenicStone.fbx` | `prop.scenic_stone` | 宽 **2.2m** × 高 **0.7m**；Pivot 在底面中心 | 500–1.5k Tris；圆润苔藓巨石底座 |
| **P1** | **晨曦花谷拱门**（H1 地标） | `landmarks/dawn_arch.blend`<br>→ `Landmarks/SM_DawnValleyArch.fbx` | `landmark.dawn_valley` | 宽 **6m** × 高 **4.8m**；Pivot 在底面中心 | 3k–8k Tris；藤蔓繁花木石拱门 |
| **P1** | **暮色湖畔木栈道与灯台**（H2 地标） | `landmarks/dusk_pier.blend`<br>→ `Landmarks/SM_DuskLakePier.fbx` | `landmark.dusk_lake` | 长 **12m** × 宽 **3m**；Pivot 在岸端底面 | 3k–10k Tris；水岸木栈道 + 末端呼吸冥想圆台（远景小灯塔可拆 `SM_LakeLighthouse.fbx`） |
| **P1** | **雨雾石阶与古灯龛**（S1 地标） | `landmarks/rain_shrine.blend`<br>→ `Landmarks/SM_RainForestShrine.fbx` | `landmark.rain_forest` | 宽 **4m** × 高 **3.5m**；Pivot 在底面中心 | 3k–8k Tris；苔藓石阶 + 庇雨小灯龛 |
| **P1** | **萤火幽谷微光拱门**（S2 地标） | `landmarks/firefly_gate.blend`<br>→ `Landmarks/SM_FireflyGorgeGate.fbx` | `landmark.firefly_gorge` | 宽 **5.5m** × 高 **5m**；Pivot 在底面中心 | 3k–8k Tris；古藤与水晶交织的幽谷门廊 |
| **P2** | **旅人主角**（可选） | `characters/traveler.blend`<br>→ `Characters/SK_Traveler.fbx` | `character.player` | 高 **1.60m**；Pivot 在双脚底面中心 | 6k–15k Tris；标准 Humanoid 骨骼（兼容 Starter Assets 走跑跳动画） |

---

## 2. Blender 导出 FBX 零踩坑校验单

1. **单位**：`Metric`，`Unit Scale = 1.0`；
2. **变换归零**：导出前对所有网格与骨架执行 `Ctrl + A → Apply All Transforms`；
3. **法线检查**：开启 Viewport Overlays → `Face Orientation`，确认所有可见面为蓝色无红色翻转面；
4. **材质原则**：仅用 Principled BSDF + 烘焙贴图（`BaseColor` / `Emission` / `Normal` PNG，1K–2K）；避免依赖 Blender 专属程序节点；
5. **FBX 导出参数**：
   - `Include`: 勾选 `Selected Objects`
   - `Transform`: `Scale = 1.0`、`Apply Scalings = FBX All`、`Forward = -Z Forward`、`Up = Y Up`；静态网格勾选 `Apply Transform`
   - `Armature`（角色）：取消勾选 `Add Leaf Bones`
   - `Path Mode`: `Copy`（并把贴图整理至 Unity 侧 `Textures/` 文件夹）
6. **导入后绑定**：将 FBX 拖入 Unity 生成 Prefab（替换为 URP Lit 材质），在 `Assets/_Project/Config/Catalog/ArtCatalog.asset` 填入对应槽位，运行菜单 `EmoReg → 2. 检查资产绑定与场景健康` 即可即时全场景生效，无需修改任何 C# 流程脚本。
