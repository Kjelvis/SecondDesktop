# SecondDesktop 🐝🖥️

### Your macro keeps farming. You keep playing.

<img width="1568" height="588" alt="Two screens: you play a racing game on one while the macro farms on the other" src="https://github.com/user-attachments/assets/826f23ed-a256-4311-ba4a-ba3e10da4998" />

Every macro has the same problem: it steals your mouse, and your PC is stuck until it's done.

**SecondDesktop fixes that.** Windows has a hidden second desktop built in. This opens it in a window, so your macro gets its own mouse and you get yours back.

🎮 **Play** something else while it farms  
🖱️ **Two mice**, so nobody fights over yours  
🔍 **One small code file** you can read yourself  
🔒 **No internet code**, no saved passwords, no auto-update  

🇳🇴 [Norsk guide](LES_MEG.txt)

> **Early version ⚠️** Ran for hours on one Windows 11 PC. Copy and paste, staying awake and the new minimize button are **not tested yet**. Try it yourself before you leave it running.

## 🚀 Get started

**You need:** Windows 11 Pro (other versions may not work) and your Windows **password**. A PIN won't work.

1. Press **Code → Download ZIP**, then right-click the file and choose **Extract All**
2. Double-click `1_BUILD.bat` and wait for **DONE!**
3. Open `SecondDesktop.exe` and press **Yes**. Windows asks for administrator approval once
4. Type your Windows password in the Windows box
5. Close Roblox and your macro on the normal desktop, then open both inside the new one

Now start the macro, and go play. 🎉

Did Windows show a warning? Read the code first. If you're happy with it, choose **More info → Run anyway**.

## 🛠️ Something wrong?

| Problem | Try this |
|---|---|
| Black screen | Wait 2 minutes the first time |
| "Your credentials did not work" | See below |
| Copy and paste doesn't work | Tick **Copy and paste between desktops**, then connect again |
| Discord won't open inside | Use it on your normal desktop |
| "Not connected. Code ..." | Open an issue with that text |

### "Your credentials did not work"

Don't keep guessing, because Windows can lock you out for a while.

1. **Settings → Accounts → Sign-in options**: turn off "only allow Windows Hello sign-in for Microsoft accounts on this device"
2. Press **Windows + L → Sign-in options → the key icon** and sign in once with your **password**
3. Try SecondDesktop again

This makes your PC a little less safe, because your password works too and not only your PIN. Use a strong password. You can turn the setting back on later.

## 💡 Good to know

- Put other windows on top if you like. The minimize button sends it behind them
- Don't close the window or press **Windows + D** while the macro runs
- Your PC stays awake while it's connected, but the screen can still turn off
- Play something that isn't Roblox on your normal desktop
- Only one second desktop can be open at a time

## 🧹 Remove it

1. Press **Close desktop 2** and close the window
2. Run `TURN_OFF.bat`
3. Turn the Windows Hello setting back on if you changed it
4. Delete the folder

## 🔒 Stay safe

Only download this from this page. Never send your password to anyone, and don't post pictures that show your name or email.

Use it at your own risk, and follow the rules of the games you play. This project is not affiliated with Roblox, Bee Swarm Simulator, Revolution Macro or Microsoft.

## ❤️ Thanks

[MultiSeat](https://github.com/neezie1/MultiSeat) showed how Windows opens the extra desktop. The code here was written with help from Claude.

Did it work for you? Leave a ⭐ and tell us which Windows version you have. It helps the next person!

[MIT license](LICENSE)
