$s="E:\Uni-Emo-Reg_Sys\EmoRegUnity\Assets\StoreImported"
Write-Output "--- FWGrass"
Select-String -Path "$s\TriForge Assets\Fantasy Worlds - DEMO Common Files\Shaders\FWGrass.shader" -Pattern 'multi_compile_instancing','Shader "','RenderPipeline','_Wind' | Select-Object -First 10 | ForEach-Object { $_.Line.Trim() }
Write-Output "--- Polytope URP folder"
Get-ChildItem "$s\Polytope Studio\Lowpoly_Environments\URP" -Recurse -File -Exclude *.meta | Select-Object -First 15 -ExpandProperty Name
Write-Output "--- Polytope material shaders"
Get-ChildItem "$s\Polytope Studio" -Recurse -Filter *.mat | Select-Object -First 4 | ForEach-Object { $_.Name; (Select-String $_.FullName -Pattern 'm_Shader').Line }
Write-Output "--- AllSky mats"
Get-ChildItem "$s\AllSkyFree" -Recurse -Filter *.mat | ForEach-Object { $_.FullName.Replace($s,'') }
Write-Output "--- Supercyan HQ"
Get-ChildItem "$s\Supercyan Character Pack Free Sample\Prefabs" -Recurse -Filter *.prefab | Where-Object { $_.FullName -match 'High Quality' -and $_.Name -match 'male' } | ForEach-Object { $_.FullName.Replace($s,'') }
Write-Output "--- Kevin"
Get-ChildItem "$s\Kevin Iglesias" -Recurse -Include *.fbx,*.controller | Select-Object -First 15 | ForEach-Object { $_.FullName.Replace($s,'') }
Write-Output "--- Polytope prefabs"
Get-ChildItem "$s\Polytope Studio" -Recurse -Filter *.prefab | ForEach-Object { $_.FullName.Replace($s,'') }
Write-Output "--- TriForge mats shader"
Get-ChildItem "$s\TriForge Assets" -Recurse -Filter *.mat | ForEach-Object { $_.Name + ' :: ' + (Select-String $_.FullName -Pattern 'm_Shader').Line.Trim() }
