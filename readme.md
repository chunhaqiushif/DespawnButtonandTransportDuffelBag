# Despawn Button and Transport Duffel Bag (C# & 官方插件版)

《潜渊症 Barotrauma》模组「清除尸体按钮和传送遗物袋」的官方插件系统（IBarotraumaPlugin）实现

“清除尸体按钮”能够让尸体消失，并且补充了两个功能：
1. 根据生成遗物袋时内部的ID卡的阵营情况，让同阵营、中立、敌军的遗物袋显示不同颜色的灯光（绿/黄/红）
2. 如果生成后的10秒没有对其进行任何操作，则会在计时结束后传送至主潜艇的货物生成点
3. 怪物死亡不会生成遗物袋，但是通过“清除尸体按钮”使尸体消失的情况下会生成一个遗物袋

原Mod: Despawn Button [3222992798]
https://steamcommunity.com/sharedfiles/filedetails/?id=3222992798