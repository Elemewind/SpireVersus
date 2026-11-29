param([Parameter(Mandatory)][string]$GameDir)
$dll=Join-Path $GameDir data_sts2_windows_x86_64/sts2.dll
$f=[IO.File]::OpenRead($dll)
$p=[Reflection.PortableExecutable.PEReader]::new($f)
$m=[Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($p)
$ops=@{}
foreach($field in [Reflection.Emit.OpCodes].GetFields()){$op=$field.GetValue($null);$ops[[int]$op.Value -band 65535]=$op}
function NameOf([Reflection.Metadata.EntityHandle]$h){
 switch($h.Kind.ToString()){
 TypeDefinition {$v=$m.GetTypeDefinition([Reflection.Metadata.TypeDefinitionHandle]$h);return $m.GetString($v.Name)}
 TypeReference {$v=$m.GetTypeReference([Reflection.Metadata.TypeReferenceHandle]$h);return $m.GetString($v.Name)}
 MethodDefinition {$v=$m.GetMethodDefinition([Reflection.Metadata.MethodDefinitionHandle]$h);return (NameOf $v.GetDeclaringType())+'.'+$m.GetString($v.Name)}
 FieldDefinition {$v=$m.GetFieldDefinition([Reflection.Metadata.FieldDefinitionHandle]$h);return (NameOf $v.GetDeclaringType())+'.'+$m.GetString($v.Name)}
 MemberReference {$v=$m.GetMemberReference([Reflection.Metadata.MemberReferenceHandle]$h);return (NameOf $v.Parent)+'.'+$m.GetString($v.Name)}
 MethodSpecification {$v=$m.GetMethodSpecification([Reflection.Metadata.MethodSpecificationHandle]$h);return (NameOf $v.Method)}
 default {return $h.Kind.ToString()}
 }
}

$models = @{}
foreach($th in $m.TypeDefinitions){
$t=$m.GetTypeDefinition($th)
$owner=$t
while (!$owner.GetDeclaringType().IsNil) {$owner=$m.GetTypeDefinition($owner.GetDeclaringType())}
$ns=$m.GetString($owner.Namespace)
if ($ns -notmatch '^MegaCrit\.Sts2\.Core\.Models\.(Cards|Relics|Potions|Powers|Enchantments|Afflictions|Characters|Monsters)$' -or ($owner.Attributes -band [Reflection.TypeAttributes]::Abstract)){continue}
$key=$ns+'.'+$m.GetString($owner.Name)
if (!$models.ContainsKey($key)) {$models[$key]=[Collections.Generic.HashSet[string]]::new()}
foreach($mh in $t.GetMethods()){$md=$m.GetMethodDefinition($mh);if(!$md.RelativeVirtualAddress){continue}
$b=[Reflection.Metadata.PEReaderExtensions]::GetMethodBody($p,$md.RelativeVirtualAddress).GetILBytes()
for($i=0;$i -lt $b.Length;){$k=[int]$b[$i++];if($k -eq 254){$k=65024 + [int]$b[$i++]};$op=$ops[$k];switch -regex ($op.OperandType.ToString()){
'^(InlineMethod|InlineField|InlineTok|InlineType)$' {$token=[BitConverter]::ToInt32($b,$i);if ($op.OperandType -eq 'InlineMethod') {
$name=NameOf ([Reflection.Metadata.Ecma335.MetadataTokens]::EntityHandle($token))
$group=switch -Regex ($name) {
'CardSelectCmd\.FromHand$' {'private hand selection';break}
'PlayerCmd\.(Gain|Lose|Set)(Energy|Stars)' {'resources';break}
'CardFactory|CreateCard|AddGenerated' {'generation';break}
'Enchantment|Affliction' {'attached modifiers';break}
'CardPileCmd\.Draw' {'draw';break}
'CardPileCmd\.(Add|Move|Remove)' {'pile movement';break}
'CardPile|CardCmd\.(Draw|Discard|Exhaust)' {'piles';break}
'CardSelect|ChoiceContext' {'choices';break}
'^AttackCommand\.get_Results$' {'reads attack results';break}
'^DamageResult\.get_WasTargetKilled$' {'reads kill outcome';break}
'^DamageResult\.get_(UnblockedDamage|TotalDamage|BlockedDamage)$' {"reads $($name.Split('_')[-1])";break}
'DamageResult' {'other damage-result dependency';break}
'Summon|OrbCmd|OstyCmd' {'companions';break}
'PowerCmd' {'powers';break}
default {$null}
}
if ($group) {$null=$models[$key].Add($group)}
};$i+=4;break}
'^InlineSwitch$' {$i+=4+4*[BitConverter]::ToInt32($b,$i);break}
'^(InlineI8|InlineR)$' {$i+=8;break}
'^InlineVar$' {$i+=2;break}
'^ShortInlineR$' {$i+=4;break}
'^(ShortInlineBrTarget|ShortInlineI|ShortInlineVar)$' {$i++;break}
'^InlineNone$' {break}
default {$i+=4}
}}}}
$p.Dispose();$f.Dispose()
$models.GetEnumerator() | Sort-Object Key | ForEach-Object {
    [pscustomobject]@{Model=$_.Key; Dependencies=(($_.Value | Sort-Object) -join ',')}
}



