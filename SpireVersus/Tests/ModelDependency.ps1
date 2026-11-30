function Get-ModelDependency([string]$name) {
switch -Regex ($name) {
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
'PotionCmd|PotionModel' {'potion lifecycle';break}
'RelicCmd|RelicModel' {'relic lifecycle';break}
'EndOfTurnCleanup|ShouldFlush|AfterFlush|ShouldRetain' {'turn-end hand lifecycle';break}
'CreatureCmd\.(GainMaxHp|Heal)|PlayerCmd\.GainGold|SaveManager|RunManager' {'run isolation';break}
'OnPlayWrapper|CardPlayStarted|AfterCardPlayed|BeforeCardPlayed' {'play lifecycle';break}
'NCombatRoom|NRun|NCard|VfxCmd' {'scene dependency';break}
'AttackCommand|DamageCmd\.Attack' {'direct attack';break}
'CreatureCmd\.Damage' {'damage command';break}
'GeneratePlayCount|ReplayCount|EnchantPlayCount' {'play repetition';break}
'ShouldDraw|AfterPreventingDraw|AfterCardDrawn' {'draw lifecycle';break}
'PowerCmd' {'powers';break}
'Cmd\.' {'other native command';break}
default {$null}
}
}
