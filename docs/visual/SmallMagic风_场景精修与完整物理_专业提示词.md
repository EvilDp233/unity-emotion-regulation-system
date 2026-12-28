# 《基于 Unity 的情绪交互调控场景设计与实现》
# Small Magic 风格场景精修 × 完整物理 × 治愈系情绪魔法 — 专业制作提示词与技术美术规格书

> **文档定位**：本规格书既可直接作为本机 **Blender 5.3.1 + Unity 6000.3.23f1 (URP 17.3.0)** 接下来 **M1 → M2 → M3** 三个精修冲刺的唯一技术执行蓝图，也可拆段直接复制给任意 3D/Shader/Unity 编程智能体使用。  
> **视觉标杆**：参考 `patch.gg/play/nexo/small-magic`（吉卜力/动漫风蓬松树冠、齐腰丝滑交互草海、星点蓝红白单朵野花、淡紫蓝空气透视远山、青蓝六边形能量光罩 + 流动光带 + 地面共鸣符文 + 右下角技能轮盘）。  
> **学术与系统红线**：严格保持华南师范大学软件工程毕设开题定位——**无战斗、无血量、无失败惩罚、光标常显、`Esc` 随时可暂停退出**；不破坏既有 5 个基础实验场景、26 个核心脚本、PANAS 20 题前/后测及 `Formal/Demo` 三表 CSV 遥测闭环；**全部新产出严格落盘 E 盘**。

---

## 一、现状诊断与标杆差距对照（为什么当前 S2 还不够精细与完整）

| 维度 | 当前 S2 现状 | Small Magic 标杆特征 | 本轮精修目标（M1–M3） |
|---|---|---|---|
| **树木与叶冠** | Quaternius 低模树，法线硬、背光面偏死黑深绿 | 多簇蓬松吉卜力树冠，顶面暖黄绿、背光冷青蓝、受光柔和包裹 | **Blender 5.3.1 制作球面法线蓬松阔叶树与分层松针树** + 自研包裹式风格化树冠着色器 |
| **草海与野花** | 草高 0.34–0.85 m 偏短偏疏；野花偏大块黄色 | 齐腰高（0.65–1.20 m）丝滑草海，根部青绿→尖部暖金，草内零星嵌蓝/红/白单朵小花 | Blender 精制多段弧形草簇与单朵细花模型，重构高密草海 + **GPU 实时压草与冲击波草浪** |
| **远山与空气透视** | 远山偏硬灰岩面，空气纵深偏干 | 远山柔和融入**淡紫蓝空气透视雾（`#A6C5EB`）**，高空云层带暖桃粉光边 | 重构高度/距离混合空气透视雾效与低饱和度柔和远山色阶，拉开前中远景 3 层明度纵深 |
| **魔法反馈与 UI** | 仅有环境被动粒子，缺乏围绕主角的主动交互光效 | 周身青蓝六边形能量穹顶 + 流动光丝 + 地面发光符文 + 右下角极简技能轮盘 | 打造 **4 项治愈系情绪共鸣魔法 VFX** + 右下角森系玻璃感**情绪共鸣轮盘** + 非武器星灯法杖 |
| **物理系统完整度** | 树/石无碰撞体、草不交互、无涉水/滑翔/挂灯物理、主角暂为 T-Pose | 完整碰撞、流畅动作、草地随人物与法术实时弯折、丰富次级动态反馈 | 补齐 **全三层完整物理包**（精准碰撞 + 惯性/涉水/滑翔 + 交互压草/魔法草浪 + 弹簧挂灯/浮力水灯/披风摆动） |

---

## 二、总控专业提示词（Master Prompt — 可直接复用/驱动执行）

> 以下区块为完整结构化专业提示词，涵盖风格锚点、技术约束与验收硬指标：

```markdown
[ROLE & GOAL]
你是资深实时渲染技术美术（Technical Artist）、Blender 程序化风格化建模专家与 Unity 6 (URP 17) 玩法物理工程师。
你的任务是将 Unity 6000.3.23f1 + URP 17.3.0 开放世界项目 `05_OpenWorld_SylvaRealm.unity`（400m×400m 五区连续开放世界）全面升级至《Small Magic: Nexo》结合《塞尔达传说：旷野之息》《原神·蒙德》的精细画面与完整物理水准，同时严格服务于“无压情绪交互调控”毕设研究，绝不引入战斗、血条或惩罚机制。

[ART DIRECTION & COLOR PALETTE — 视觉词典]
Style Keywords: Ghibli-inspired anime stylized 3D, Small Magic vibrant meadow, Breath of the Wild painterly foliage, soft spherical-normal fluffy tree canopies, waist-high lush interactive grass ocean, pastel periwinkle-blue aerial perspective haze, luminous cyan-teal healing magic barrier VFX, soft HDR bloom, ACES filmic clarity, zero realistic muddy PBR noise.
Core Daylight Palette:
- Sky Zenith: #4D8CE8 | Sky Horizon Mist: #B2D2F2 | Cloud Rim Highlight: #FFF1E4
- Distant Mountain Haze Silhouette: #9CB6D8 (soft aerial wash, never harsh dark gray)
- Tree Canopy Sunlit Top: #C8E655 | Mid Foliage: #54A656 | Cool Shadow Base: #2E5F6E
- Grass Root Shadow: #1F6B52 | Mid Blade: #3BB354 | Sunlit Tip: #A8E64C
- Jewel Micro-Wildflowers (embedded in grass): Cobalt Blue #387CFF, Poppy Red #F25749, Daisy White #FFFDF5, Buttercup #FFD859
- Healing Magic / Resonance VFX: Core Cyan #4DF7FF, Hex Lattice #22D3EE, Ethereal Ribbon #E8FFFF, Ground Rune Glow #67F8E8, Warm Dawn Gold #FFD57A

[TECHNICAL & PERFORMANCE CONSTRAINTS]
1. Engine & Hardware: Unity 6000.3.23f1, URP 17.3.0, New Input System, Windows RTX 4060 Laptop GPU, 1920×1080 稳定 ≥ 60 FPS，全量资产使用 GPU Instancing / SRP Batcher。
2. Zero Breaking Changes: 不修改 `00_Bootstrap_Menu` ~ `04_Sad_FireflyGorge` 五个原始基础场景及既有三表 CSV / PANAS 20 题数据结构；光标始终解锁可见，Esc 随时可暂停。
3. Storage Rule: 所有新建 Blender 工程、导出 FBX、自研 HLSL 着色器、Unity 资产、日志与截图均严格写入 E 盘 `E:\Uni-Emo-Reg_Sys\` 目录。
4. Verification Rule: 每次改动必须通过 Unity GPU 实机渲染 1920×1080 多视角截图并逐图自检（零粉红材质、零悬空穿模、零贴图方块、零编译警告阻塞），验收确认后再进入下一阶段。
```

---

## 三、Blender 5.3.1 风格化资产建模提示词与规范（冲刺 M1）

使用本机 **Blender 5.3.1**（通过 Python `bpy` 批处理建模 + 球面法线烘焙，工程存 `E:\Uni-Emo-Reg_Sys\assets_src\blender\`，FBX 导出至 `E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\_Project\Art\Models\StylizedWorld\`）：

### 3.1 吉卜力/Small Magic 蓬松阔叶树（3 套变体：`SM_Broadleaf_A/B/C.fbx`）与大树地标（`SM_GreatTree_Hero.fbx`）
- **树干与枝桠**：有机弯曲渐变柱体 + 分叉主枝 + 根部喇叭形入土扩张（下沉余量 `0.6 m` 确保坡地零悬空）；风格化木纹 UV；独立子材质槽 `M_Bark`。
- **蓬松多簇叶冠（核心精修技术）**：
  - 由 4–7 个相互交叠的椭球形叶簇团（Canopy Lobes）构成饱满柔和的云朵剪影；
  - 在叶簇表面散布大量朝向外侧的多边形交叉叶卡（Leaf Cards，带手绘柔和 5 瓣蓬松簇状 Alpha 贴图，单棵树 `1,400–2,800` 三角面，兼顾近景细腻与远景 60 FPS）；
  - **关键一步——Blender `DataTransfer` 球面法线烘焙**：用包围叶簇的平滑法线代理球体向所有叶卡传递 `CUSTOM_NORMAL`，彻底消除单张叶片的黑硬折痕，使光照如油画云朵般包裹过渡！
  - **顶点色通道编码**：`R` = 树冠由内向外 AO（`0.28 → 1.0`），`G` = 枝梢微风抖动权重，`B` = 相对树高渐变（供 Shader 混入暖黄绿顶光与冷青蓝底影）。

### 3.2 动漫分层松柏树（3 套变体：`SM_Conifer_A/B/C.fbx`）
- 4–6 层错落垂坠的锯齿状松针扇叶裙（参照参考图左侧前景高大松树的清晰锯齿层次），同样烘焙向外倾斜的柔和锥面法线，避免传统圆锥块面感。

### 3.3 齐腰丝滑草簇与星点单朵细花（`SM_GrassClump_Tall.fbx` / `SM_GrassClump_Lush.fbx` / `SM_Flower_Blue/Red/White.fbx`）
- **多段弯曲草簇**：每簇由 7–11 根 3 段折弯的锥形实体草叶组成（高度 `0.75–1.15 m`，顶端自然微倾，无僵硬十字交叉片），底端窄、中段饱满、叶尖收锐；顶点色 `R` 存底部环境遮蔽、`G` 存高度弯折权重（`0` 根部钉死地面 → `1` 草尖受风与人物物理拨动）。
- **星点单朵细花**：纤细弯曲花茎 + 小巧精致的 5 瓣单花朵（钴蓝、罂粟红、雏菊白、暖黄 4 色独立柔和材质），高度略低于齐腰草尖，呈“繁星落草海”的克制精致点缀。

### 3.4 治愈系主角与环境动态道具（`M1` 建模，`M2` 绑定物理）
- **共鸣花灵法杖（`SM_ResonanceStaff.fbx`）**：温润曲木杖身 + 顶端悬浮透明水晶棱镜 + 缠绕柔光青金花瓣环，绑定至主角右手挂点（明确为情绪共鸣引导杖，非战斗武器）。
- **林间花精灵伴侣（`SM_FlowerFairy.fbx`）**：带独立 `Wing_L` / `Wing_R` 骨骼与柔和半透明光翼材质，替换原版简陋占位模型，接入现有 `FlowerFairyController`。
- **物理晃动木质挂灯（`SM_HangingLantern.fbx`）** & **湖面浮力祈愿灯（`SM_LakeFloatLantern.fbx`）**：带独立灯架与可摆动灯笼主体，供 M2 挂载弹簧摆动与水面浮力脚本。

---

## 四、URP 17 自研着色器与空气透视规范（冲刺 M1–M2）

### 4.1 `EmoReg_StylizedTreeCanopy.shader`（蓬松树冠着色器）
- **球面包裹式卡通油画光影**：`ndL = dot(N_spherical, L) * 0.5 + 0.5`，以双阶平滑阈值 `smoothstep(0.26, 0.72, ndL)` 在**冷青蓝阴影色（`_ShadowTint`）**、**翠绿主色（`_MidColor`）**与**暖黄绿受光顶色（`_SunTipColor`）**之间柔滑过渡；叠加顶点色 `R` 内腔柔和 AO 与逆光边缘次表面透光（SSS Rim）。
- **双频风动**：低频树冠整体摇曳 + 高频叶片微颤（由顶点色 `G` 驱动），与草海风浪同相。
- **空气透视混合**：按相机距离平滑混入淡紫蓝高空大气雾色，确保中远景树木自动呈现出参考图般的梦幻柔和色调。

### 4.2 `EmoReg_StylizedFoliage.shader` 升级版（GPU 实时物理压草 + 魔法冲击波草浪）
- 新增全局 Shader 变量（由 `FoliageInteractionBridge.cs` 每帧写入）：
  - `float4 _EmoPlayerPos`（`xyz` = 主角脚底世界坐标，`w` = 拨草影响半径 `1.45 m`）
  - `float4 _EmoPlayerVel`（`xyz` = 主角水平速度，增强奔跑/滑翔掠过时的顺势倒伏感）
  - `float4 _EmoPulse0`、`float4 _EmoPulse1`（`xyz` = 情绪魔法波源中心，`w` = 当前扩散半径）+ `float4 _EmoPulseParams`（波环宽度、压弯强度、高光微光染绿系数）
- **顶点物理弯折算法**：
  1. 人物靠近时，计算草叶相对人物的水平外推向量，按 `(1 - dist / radius)^2 * bendMask` 将草叶平滑压倒并轻微下沉，形成自然“人物走过草海分道”效果；
  2. 释放「呼吸共鸣结界」或「清风驱雾波」时，环形冲击波扫过草海，触发清晰可见的**360° 向外起伏草浪 + 波峰一闪而过的青金微光**；
  3. 同步叠加大尺度风浪明暗条纹（Wind Gust Albedo/Translucency Tint），让整片草海在静止画面中也呈现灵动波纹。

### 4.3 治愈系「情绪共鸣魔法」三大核心 VFX 着色器（直接对标参考图精髓）
1. **`EmoReg_EmotionBarrierDome.shader`（六边形呼吸共鸣光罩）**：
   - 程序化球面六边形蜂窝晶格（Hex Grid Distance Field，无需大贴图即可保持锐利边缘）；
   - 视角菲涅尔边缘强辉光（`pow(1 - saturate(dot(N, V)), 2.6)`）+ 呼吸脉动波纹沿球面自下而上流淌；
   - **`SampleSceneDepth` 地表交界柔和发光带**：光罩与草地/湖面相交处自动泛起一圈明亮青白光晕；
   - 绑定呼吸节律参数 `_BreathPhase`（吸气 4s 柔和舒展、呼气 4s 温润收拢），无压引导高唤醒平稳与焦虑舒缓。
2. **`EmoReg_EnergyRibbon.shader`（缠绕流光丝带）**：
   - 沿 3D 螺旋贝塞尔轨迹生成多条柔和弯曲光带，UV 滚动流动渐变 + 头部高亮尾端羽化 + Additive HDR 泛光，环绕在呼吸光罩表面或随「微光牵引」飞向收集目标。
3. **`EmoReg_GroundRuneRing.shader`（地面共鸣符文光阵）**：
   - 贴合地形/草底的柔和青金森系植物几何纹样（非攻击性符阵，采用花瓣与同心圆几何纹），随能力激活缓慢旋转并照亮周边草叶。

### 4.4 淡紫蓝空气透视与远山色彩精修
- 为远山地形与远景建立更柔滑的高低差与淡紫蓝/天青空气透视雾效（日间雾色 `#B4CEF0`，降低远山高对比黑灰噪点），使远山呈现参考图背景那种“轻盈通透、推远空间感”的动漫山峦剪影。

---

## 五、全三层完整物理系统架构规范（冲刺 M2）

### 第一层：全场景精准碰撞体与角色完整运动物理
1. **零穿模世界碰撞审计 (`WorldColliderAuditor`)**：
   - 所有树木挂精确贴合树干的 `CapsuleCollider`（仅阻挡树干、不阻挡上方树冠与镜头）；
   - 所有岩石、悬崖、石阵祭坛、木栈道板与护栏柱挂 `MeshCollider` / `BoxCollider`；
   - 建立清晰物理层（`Default`、`Terrain`、`FoliageNoCollide`、`WaterTrigger`、`Interactable`、`Player`、`CameraIgnore`），杜绝相机被细枝小花弹跳。
2. **增强型角色控制器 (`ThirdPersonMotor` 升级版)**：
   - **流畅惯性 Locomotion**：起步加速/急停减速阻尼、转向平滑插值、地面坡度检测（陡坡 `> 42°` 平缓滑落而非卡死）；
   - **跳跃与落地物理反馈**：保留土狼时间（Coyote Time `0.14s`）与预输入跳跃（Jump Buffer `0.14s`），落地依据下落速度触发轻柔草尘粒子与微型压草涟漪脉冲；
   - **暮色湖畔涉水物理**：实时检测相对 `WaterLevel (12.6m)` 水深——浅水区（水深 `0.05–0.85m`）施加温和涉水阻力（`speed * 0.72`）并在脚步处生成扩散水面波纹环与细碎水花；深水边界（`> 0.95m`）温和浮力回推，绝不溺水死亡或掉入水底；
   - **风之翼柔和滑翔与上升气流物理**：在空中按 `Space` 张开光翼滑翔（低重力 `-2.8 m/s²`、平缓滑翔速度 `6.8 m/s`、空气阻力平滑收敛）；在晨曦花谷高坡与萤火幽谷设置可视化**螺旋上升气流区（`UpdraftZone`）**，进入后获得平缓持续升力。
3. **弹簧臂防穿模第三人称镜头 (`OrbitCameraController` 升级版)**：
   - 支持**鼠标右键拖拽同时调节水平偏航（Yaw）与俯仰（Pitch，`-10° ~ +58°`）** + **滚轮平滑拉近/拉远（`3.2m ~ 8.5m`）**；
   - `SphereCast` 半径 `0.28m` 弹簧臂防穿墙/防钻地/防入水；奔跑与滑翔时轻微平滑拉开 FOV（`52° → 58°`）；**始终保持鼠标光标解锁可见**。

### 第二层：GPU 实时植被与魔法力场物理联动 (`FoliageInteractionBridge`)
- 实时将主角坐标/速度与最多 2 路正在扩散的情绪魔法脉冲波同步给 GPU 全局变量；
- 人物走/跑/跳/落地、释放「清风驱雾波」、展开「呼吸共鸣结界」均实时驱动周围百米内草海、野花与灌木产生物理弯折与波纹传导。

### 第三层：动态环境刚体与次级惯性物理
1. **物理摆动挂灯 (`SwayingLanternPhysics`)**：所有灯柱改为带悬臂的木质/石质挂灯，灯笼主体由阻尼单摆/弹簧方程驱动，实时响应场景风浪与主角触碰轻晃；
2. **湖面浮力祈愿灯 (`LakeFloatingLantern`)**：暮色湖畔水面漂浮 12 盏柔和暖光水灯，按水体 Shader 同源波高函数实时计算浮力上下起伏与倾角摇曳，主角涉水或释放清风波时轻轻推开荡漾；
3. **主角披风与法杖垂饰次级惯性摆动 (`SecondarySpringSway`)**：奔跑、转身、跳跃与滑翔时产生平滑跟风惯性摆动，配合 `Kevin Iglesias` / 自带人形动画状态机（Idle / Walk / Run / Jump / Glide / CastResonance），彻底消除 T-Pose 僵硬感。

---

## 六、治愈系「情绪共鸣魔法」与森系极简轮盘 UI 规范（冲刺 M2）

对标参考图右下角的清晰环形技能轮盘，将其无压化重构为 **4 格森系毛玻璃情绪共鸣轮盘（`EmotionResonanceWheelUI`）**，支持数字键 `1–4` / 鼠标点击 / 右键或 `Q` 快捷施放，光标常显、无冷却焦虑：

| 槽位 | 治愈魔法名称 | 视觉与物理表现 | 对应情绪调节路径联动 |
|---|---|---|---|
| `1` | **微光牵引（Lumina Draw）** | 法杖顶端绽放青金星芒，数条流动光带飞向周围光种/回声灯柱，并吸引林间花精灵盘旋靠近 | `Happy_Maintain`（晨曦花谷收集微光）& `Sad_ToPositive`（萤火幽谷唤醒灯柱） |
| `2` | **呼吸共鸣结界（Breath Sanctuary）** | 角色周身展开**青蓝六边形发光能量穹顶 + 缠绕白色流光丝带 + 地面共鸣花纹光阵**，随 4s 吸气/4s 呼气节律柔和胀缩并压开周身草浪 | `Happy_CalmDown`（暮色湖畔木栈道呼吸引导） |
| `3` | **清风驱雾波（Zephyr Bloom）** | 以主角为中心向外扩散一道翠青流光风环，实时掀起 360° 齐腰草海波浪、吹散林间雾气、催开沿途星点野花 | `Sad_ToCalm`（雨雾深林驱散阴霾见晴光） |
| `4` | **风之翼滑翔（Sylva Glide）** | 展开轻盈青金半透明光翼，借助高坡与上升气流无压滑翔俯瞰五区风景，落地触发柔和微光草浪 | 全五区通用（尤其适配南区晨曦花谷滑翔高坡与东区萤火幽谷） |

---

## 七、确认后的 3 冲刺执行路线与量化验收标准

你确认本专业提示词后，我们将严格按以下 **3 个带实机 1080p 截图验收的小冲刺**推进（每完成一个冲刺，先自检修复所有瑕疵，再把实机截图发你确认）：

1. **冲刺 M1（美术精修 + 魔法光效切片验收）**：
   - 启动本机 **Blender 5.3.1** 脚本化生成并导出：球面法线蓬松阔叶树 ×3、大树地标 ×1、分层松树 ×3、齐腰弧形草簇 ×2、钴蓝/红/白星点细花 ×3、共鸣星灯法杖 ×1、林间花精灵 ×1、可摆动挂灯与湖面水灯 ×2；
   - 编写并部署 `StylizedTreeCanopy`、升级版 `StylizedFoliage`（支持压草+魔法草浪）、`EmotionBarrierDome`（六边形光罩）、`EnergyRibbon`（流光丝带）、`GroundRuneRing`（地面共鸣纹）；
   - 将以上精修资产与淡紫蓝空气透视全面铺装至 `05_OpenWorld_SylvaRealm.unity`，输出 **M1 对标参考图 8 视角 1080p 截图**（含主角持杖展开六边形呼吸光罩 + 齐腰草海 + 蓬松树冠近中远景特写）供你确认。
2. **冲刺 M2（全三层完整物理 + 主角动画去 T-Pose + 情绪轮盘 UI）**：
   - 全场景碰撞体审计挂装、主角 `Animator` 状态机绑定（Idle/Walk/Run/Jump/Glide/Cast，彻底告别 T-Pose）、法杖右手挂载、花精灵伴随飞行；
   - 落地全三层物理（惯性/涉水波纹/滑翔气流 + GPU 踩草与魔法草浪 + 弹簧挂灯/湖面水灯浮力/披风摆动）与防穿模弹簧臂镜头；
   - 落地右下角极简森系情绪轮盘 UI 与 4 项治愈系情绪共鸣魔法实机触发，输出 **M2 物理交互与魔法释放多态截图**（压草分道、涉水波纹、六边形呼吸结界、清风草浪波、滑翔空中视角）供你确认。
3. **冲刺 M3（主流程五区闭环整合 + 自动化回归 + 中期论文插图更新）**：
   - 将 `05_OpenWorld_SylvaRealm.unity` 无缝接入现有 `AppFlowController` / `RegulationStageController`（4 条情绪路径自动传送至对应区域并驱动 `OpenWorldAtmosphereController` 进度演进，保留原 5 个独立场景作为兼容回退，完整保留 PANAS 20 题前/后测与三表 CSV）；
   - 运行 `EmoRegValidationRunner` 与开放世界物理/碰撞专项回归验证（0 Errors / 0 Failures，RTX 4060 ≥ 60 FPS）；
   - 将精美实机对比截图同步回中期论文第 5 章图位，冲刺 2027-01-04 至 01-11 中期提交。
