# M1 阶段确认：Small Magic 风格 Blender 5.3.1 精模资产、URP 17 着色器与光效升级

> **阶段定位**：M1（Blender 5.3.1 无头精模管线 17 套 FBX + 4 张手绘风格贴图 + 5 套 URP 17.3.0 核心自研着色器 + 淡紫罗兰 `#B4CEF0` 大气透视薄雾 + 8 张 1920×1080 GPU 实景验收截图）  
> **升级场景**：`E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Scenes\OpenWorld\05_OpenWorld_SylvaRealm.unity`  
> **构建脚本**：`E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Scripts\Editor\M1SmallMagicUpgradeBuilder.cs`  
> **Blender 源码与审计**：`E:\Uni-Emo-Reg_Sys\assets_src\blender\stylized_world_master.blend`、`generate_stylized_world.py`、`sm_textures.py`、`verify_fbx_audit.py`、`asset_audit.json`（**`all_pass = true`**，`fbx_count = 17`）  
> **纯 E 盘落盘**：全部 17 套 FBX、4 张贴图、37 个 URP 17 材质（0 粉红报错）、18 个 Prefab 及 8 张 M1 1920×1080 实机截图均位于 `E:\Uni-Emo-Reg_Sys\`。

---

## 一、Blender 5.3.1 无头建模资产与贴图审计清单（`asset_audit.json`：`all_pass = true`）

全部模型均经 Blender `5.3.1` 无头批处理生成并执行二次重导体检（导出参数锁定：`-Z Forward, Y Up`、`apply_unit_scale=True`、`FBX_SCALE_ALL`、`bake_space_transform`、三角化、线性浮点顶点色与自定义球面/圆锥法线，树冠自定义法线相对平面叶卡偏移 `40°+`，如 `SM_Broadleaf_A` 树冠平均偏移 `45.23°`）。所有树木根部向下延伸至 `Y = -0.60 m`（世界母树延伸至 `Y = -1.124 m`），杜绝斜坡悬空。

### 1.1 17 套 FBX 资产审计表（`EmoRegUnity/Assets/_Project/Art/Models/StylizedWorld/`）

| 序号 | FBX 文件名 | 三角面数 | Unity 高度范围（`minY ~ maxY`, m） | 材质槽位契约 | 关键几何与枢轴校验 | 审计结果 |
|---:|---|---:|---|---|---|---|
| 1 | `SM_Broadleaf_A.fbx` | 2,201 | `-0.608 ~ 8.872` | `M_Bark, M_Canopy` | 5 团蓬松树冠、球面自定义法线、顶点色 R(AO)/G(风摆)/B(高度) | `valid=true` |
| 2 | `SM_Broadleaf_B.fbx` | 2,399 | `-0.604 ~ 10.101` | `M_Bark, M_Canopy` | 6 团蓬松树冠、880–952 叶卡、斜坡深埋树根 | `valid=true` |
| 3 | `SM_Broadleaf_C.fbx` | 2,499 | `-0.604 ~ 7.914` | `M_Bark, M_Canopy` | 7 团蓬松树冠、自定义法线与顶点色完整 | `valid=true` |
| 4 | `SM_GreatTree_Hero.fbx` | 8,500 | `-1.124 ~ 20.179` | `M_Bark, M_Canopy` | 20.2 m 中央地标母树、3 层 18 团树冠、2,324 叶卡、6 条外展巨根 | `valid=true` |
| 5 | `SM_Conifer_A.fbx` | 2,100 | `-0.601 ~ 11.358` | `M_Bark, M_Canopy` | 5 层下垂锯齿针叶枝冠、外倾圆锥自定义法线 | `valid=true` |
| 6 | `SM_Conifer_B.fbx` | 2,364 | `-0.601 ~ 14.455` | `M_Bark, M_Canopy` | 6 层下垂锯齿针叶枝冠、雨雾深林高耸剪影 | `valid=true` |
| 7 | `SM_Conifer_C.fbx` | 1,836 | `-0.601 ~ 8.776` | `M_Bark, M_Canopy` | 4 层下垂锯齿针叶枝冠、斜坡深埋树根 | `valid=true` |
| 8 | `SM_GrassClump_Tall.fbx` | 110 | `-0.030 ~ 1.054` | `M_Grass` | 11 片弯曲三段 V 截面草叶（无十字 X 卡片），G 通道根部固定 | `valid=true` |
| 9 | `SM_GrassClump_Lush.fbx` | 170 | `-0.030 ~ 0.825` | `M_Grass` | 17 片饱满草丛叶片，与 `Terrain` GPU 实例化无缝衔接 | `valid=true` |
| 10 | `SM_Flower_Blue.fbx` | 530 | `-0.030 ~ 0.765` | `M_FlowerStem, M_Petal_Blue, M_FlowerCenter` | 3 朵五瓣星点钴蓝野花，单网格合并供 GPU 实例化 | `valid=true` |
| 11 | `SM_Flower_Red.fbx` | 530 | `-0.030 ~ 0.783` | `M_FlowerStem, M_Petal_Red, M_FlowerCenter_Dark` | 3 朵五瓣罂粟红野花 | `valid=true` |
| 12 | `SM_Flower_White.fbx` | 530 | `-0.030 ~ 0.716` | `M_FlowerStem, M_Petal_White, M_FlowerCenter` | 3 朵五瓣雏菊白野花 | `valid=true` |
| 13 | `SM_Flower_Yellow.fbx` | 530 | `-0.030 ~ 0.691` | `M_FlowerStem, M_Petal_Yellow, M_FlowerCenter` | 3 朵五瓣毛茛黄野花 | `valid=true` |
| 14 | `SM_ResonanceStaff.fbx` | 1,340 | `-0.500 ~ 1.065` | `M_StaffWood, M_StaffCrystal, M_StaffGold` | 1.565 m 治愈共鸣木杖，握把枢轴 `Y=0`，悬浮水晶中心 `(0, 0.97, 0)` | `valid=true` |
| 15 | `SM_FlowerFairy.fbx` | 3,696 | `-0.258 ~ 0.551` | 7 槽位（含 `M_FairyWing`, `M_FairyGlow`） | 精准含子枢轴 `Wing_L (-0.05, 0.155, -0.06)` 与 `Wing_R (0.05, 0.155, -0.06)`，已绑定 `ArtCatalog` 为 `BoundPrefab` | `valid=true` |
| 16 | `SM_HangingLantern.fbx` | 966 | `-0.400 ~ 2.604` | `M_LanternWood, M_LanternMetal, M_LanternPaper, M_LanternGlow` | 精准含子枢轴 `LanternPivot (0, 2.36, 0.86)`，仅灯笼本体摆动 | `valid=true` |
| 17 | `SM_LakeFloatLantern.fbx` | 892 | `-0.035 ~ 0.176` | `M_LotusPetal, M_LotusPad, M_LanternGlow` | 莲瓣许愿水灯，枢轴精准位于水线 `Y=0` | `valid=true` |

### 1.2 4 张程序手绘贴图（`EmoRegUnity/Assets/_Project/Art/Models/StylizedWorld/Textures/`）

| 贴图文件 | 分辨率 | 通道 | 大小 | 用途与关键特性 |
|---|---:|---:|---:|---|
| `Tex_SM_LeafCluster.png` | `1024×1024` | RGBA (4) | 365,185 B | 五裂吉卜力蓬松叶簇贴图，含 Alpha 外扩防黑边（Alpha Bleed） |
| `Tex_SM_PineNeedle.png` | `512×1024` | RGBA (4) | 321,045 B | 锯齿分层松针叶卡贴图，含 Alpha Bleed |
| `Tex_SM_Bark.png` | `1024×1024` | RGBA (4) | 530,448 B | 无缝平铺手绘柔和树皮纹理 |
| `Tex_SM_FairyWing.png` | `1024×1024` | RGBA (4) | 708,201 B | 半透明虹彩花瓣蝶翼纹理，经 `URP/Unlit Transparent` 渲染实现 `alpha==0` 零方片伪影 |

---

## 二、5 套 URP 17.3.0 核心自研着色器与光效架构

在 `EmoRegUnity/Assets/_Project/Art/Shaders/` 下共交付 5 套 M1/M2 Small Magic 核心 URP 17 着色器，并由 `M1SmallMagicUpgradeBuilder` 自动生成 **`37` 个 URP 17 材质**（`Assets/_Project/Art/Generated/M1_SmallMagic/Materials/`，回归审计 **`0` 粉红/报错着色器**）与 **`18` 个 Prefab**（17 套标准资产 + 金叶阔叶树变体）：

| 序号 | 着色器文件与路径 | 着色器名称 | 核心渲染与光效机理 |
|---:|---|---|---|
| 1 | `Assets/_Project/Art/Shaders/EmoReg_StylizedTreeCanopy.shader` | `EmoReg/StylizedTreeCanopyURP` | 吉卜力三段包络卡通着光（阴影青绿 `#2E5F6E` → 中调翠绿 `#54A656` → 受光金绿 `#C8E655`）、顶点色 R 暗部 AO / B 高度渐变、逆光 SSS 透光缘、双频风摆（同步 `ShadowCaster`）、全局大气透视薄雾、`Cull Off` 与 GPU Instancing |
| 2 | `Assets/_Project/Art/Shaders/EmoReg_StylizedFoliage.shader` | `EmoReg/StylizedFoliageURP` | 齐腰深翠草地（`#12543A → #5EC842`，`0.72–1.04 m`）、大尺度滚动风浪高光带、GPU 实时角色拨草与速度拖尾（`_EmoPlayerPos`/`_EmoPlayerVel`）、双槽 360° 魔法草浪冲击波（`_EmoPulse0`/`_EmoPulse1`）、根部锚定与淡紫罗兰大气薄雾 |
| 3 | `Assets/_Project/Art/Shaders/EmoReg_EmotionBarrierDome.shader` | `EmoReg/EmotionBarrierDomeURP` | 无畸变球面三平面六边形蜂巢 SDF、双面强菲涅尔发光边缘、呼吸引导上涌光波、基于 `SampleSceneDepth` 的地面/水面交界发光环（HDR Bloom 友好） |
| 4 | `Assets/_Project/Art/Shaders/EmoReg_GroundRuneRing.shader` | `EmoReg/GroundRuneRingURP` | 非战斗植物学曼陀罗同心法阵与八瓣莲纹；支持 `_BandMode=0`（抬高式悬浮草面符文盘 `groundY + 0.36..0.64 m`）与 `_BandMode=1`（360° 16 枚直立植物符文光环 `groundY + 0.34..1.02 m`），在齐腰草地中清晰通透 |
| 5 | `Assets/_Project/Art/Shaders/EmoReg_EnergyRibbon.shader` | `EmoReg/EnergyRibbonURP` | 加法混合（`Blend SrcAlpha One`）白青芯体光带，支持沿 `UV.x` 流动光首与柔化拖尾，驱动呼吸结界螺旋丝带与「微光牵引」贝塞尔光流 |

### 大气透视与昼夜天光同步
- **淡紫罗兰大气透视薄雾（`#B4CEF0`）**：通过 `FoliageInteractionBridge` 全局注入 `_EmoAerialHazeColor` 与 `_EmoAerialHazeParams`（`65 m ~ 335/340 m` 远景渐变），使远山与树林层次呈现柔和童话通透感。
- **动态情绪氛围同步**：`OpenWorldAtmosphereController.ApplyMoodState()` 在运行时实时同步雾色与植被大气薄雾强度（萤火幽谷星夜 `0.36`、雨雾深林 `0.50`、晴日/暮色 `0.60`），杜绝夜景/落日下树冠发白。
- **萤火幽谷星夜天空盒升级**：`FireflyGorge.startSkybox` 升级为 `Assets/_Project/Art/Generated/M1_SmallMagic/Materials/M_SM_FireflyNightSky.mat`（`Skybox/Cubemap`，源自 `AllSky_Night_MoonBurst Equirect.mat`，色调 `(0.58, 0.68, 0.92)`、曝光 `1.85`），彻底取代旧版 `Mobile/Skybox` 纯黑虚空。

---

## 三、M1 全部 8 张 1920×1080 实机 GPU 验收截图

全部 8 张截图均于 Pass 3 终版重新采图并经 `verify-emoreg` 校验 `1920×1080` 有效（`bad_shots = 0`），路径位于 `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\`：

| 序号 | 截图文件 | 绝对路径 | 视觉验证要点 |
|---:|---|---|---|
| 1 | `M1_01_smallmagic_hero_sanctuary.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_01_smallmagic_hero_sanctuary.png` | Small Magic 主视角基准：青色六边形呼吸结界、螺旋光带、高出齐腰草丛的悬浮植物符文阵与直立符文光环 |
| 2 | `M1_02_central_meadow_greattree.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_02_central_meadow_greattree.png` | 中央大草原与 20.2 m `SM_GreatTree_Hero` 地标母树、淡紫罗兰 `#B4CEF0` 远景薄雾与四色星点野花 |
| 3 | `M1_03_dawn_valley_grass_flowers.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_03_dawn_valley_grass_flowers.png` | 南区·晨曦花谷（`Happy_Maintain`）：齐腰深翠弯曲草叶、钴蓝/罂粟红/雏菊白/毛茛黄四色野花与暖金晨光 |
| 4 | `M1_04_dusk_lake_pier_lanterns.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_04_dusk_lake_pier_lanterns.png` | 西区·暮色湖畔（`Happy_CalmDown`）：清晰无遮挡木栈道、`SM_HangingLantern` 挂灯与 12 盏湖面漂浮莲灯 |
| 5 | `M1_05_rain_forest_conifers_sunbeams.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_05_rain_forest_conifers_sunbeams.png` | 北区·雨雾深林（`Sad_ToCalm`）：`SM_Conifer_A/B/C` 分层锯齿针叶林与穿透林冠的丁达尔体积光束 |
| 6 | `M1_06_firefly_gorge_twilight_sunrise.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_06_firefly_gorge_twilight_sunrise.png` | 东区·萤火幽谷（`Sad_ToPositive`）：升级后的深靛蓝星云夜空（`M_SM_FireflyNightSky`）、脉冲萤火与峡谷岩壁修正 |
| 7 | `M1_07_canopy_spherical_normals_closeup.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_07_canopy_spherical_normals_closeup.png` | 树冠近景特写：球面自定义法线消除平板叶卡感，呈现连续柔和的吉卜力三段包络明暗过渡 |
| 8 | `M1_08_hero_staff_fairy_closeup.png` | `E:\Uni-Emo-Reg_Sys\docs\visual\screenshots\M1\M1_08_hero_staff_fairy_closeup.png` | 主角 + `SM_ResonanceStaff` 共鸣法杖 + `PF_SM_FlowerFairy` 花精灵近景：自然垂臂握杖（零 T-Pose）、透明蝶翼零方片边缘 |

### 实景预览

#### 1. Small Magic 基准视角：呼吸结界与植物符文阵
![M1_01_smallmagic_hero_sanctuary](./screenshots/M1/M1_01_smallmagic_hero_sanctuary.png)

#### 2. 中央大草原与 20.2 m 地标母树
![M1_02_central_meadow_greattree](./screenshots/M1/M1_02_central_meadow_greattree.png)

#### 3. 南区·晨曦花谷：齐腰草海与四色微野花
![M1_03_dawn_valley_grass_flowers](./screenshots/M1/M1_03_dawn_valley_grass_flowers.png)

#### 4. 西区·暮色湖畔：木栈道、挂灯与湖面水灯
![M1_04_dusk_lake_pier_lanterns](./screenshots/M1/M1_04_dusk_lake_pier_lanterns.png)

#### 5. 北区·雨雾深林：针叶松林与丁达尔光束
![M1_05_rain_forest_conifers_sunbeams](./screenshots/M1/M1_05_rain_forest_conifers_sunbeams.png)

#### 6. 东区·萤火幽谷：深靛星夜天空与荧光峡谷
![M1_06_firefly_gorge_twilight_sunrise](./screenshots/M1/M1_06_firefly_gorge_twilight_sunrise.png)

#### 7. 球面法线树冠三段卡通着光特写
![M1_07_canopy_spherical_normals_closeup](./screenshots/M1/M1_07_canopy_spherical_normals_closeup.png)

#### 8. 旅人主角、治愈共鸣法杖与林间花精灵近景
![M1_08_hero_staff_fairy_closeup](./screenshots/M1/M1_08_hero_staff_fairy_closeup.png)
