# 🌲 Terraria TShock 6.2.1 & Epic Large World 24/7 Cloud Server

👉 **Live IP & Port:** [SERVER_STATUS.md](./SERVER_STATUS.md)

## ✨ අලුත් Features
1. **TShock v6.2.1 (Terraria 1.4.5.8):** `/setup`, `/register`, `/login`, anti-grief, warps, admin commands, සහ persistent SQLite database (`tshock/` folder එකේ save වේ). *(1.4.6.1 clients සඳහා `vanilla-1461` තෝරන්න).*
2. **Epic Large World Seeds (`05162020` Default):**
   * `05162020` (**Drunk World**): Corruption සහ Crimson දෙකම + සියලුම Ores + Giant Living Trees + Party Girl starter + rich loot!
   * `getfixedboi` (**Zenith Seed**): Secret seeds ඔක්කොම එකතු වුණු ultra-chaos world එක.
3. **Smooth Performance (`npcstream=15`):** Enemy rubber-banding / stutter අවම කර ඇත.

## 🌐 සැමවිටම එකම Static IP + Port එකක් ගන්නේ කොහොමද? (100% Free!)
`bore.pub` වල restart වෙන හැම වෙලාවෙම port එක වෙනස් වෙනවා + US server නිසා ping වැඩියි. **හැමදාම එකම IP + Port එකයි, අඩු Ping (Asia Anycast) එකයි නොමිලේ ගන්න:**
1. [playit.gg](https://playit.gg) එකේ **Free Account** එකක් හදන්න (සල්ලි/Card මොකුත් ඕන නෑ, API key හදන්න ඕනෙත් නෑ).
2. **Agents -> Create Agent (Docker / Linux)** ගිහින් **Agent Secret Key** එක copy කරගන්න (නැත්නම් Agents -> Create Tunnel -> Terraria TCP+UDP 7777 add කරන්න).
3. මේ GitHub Repo එකේ **Settings -> Secrets and variables -> Actions -> New repository secret** ගිහින්:
   * Name: `PLAYIT_SECRET_KEY`
   * Value: Copy කරගත් Agent Secret Key එක paste කරන්න.
4. දැන් හැම restart එකකදීම එකම static IP + Port එක ලැබේවි, lag එකත් ගොඩක් අඩු වේවි!
