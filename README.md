# SecondDesktop 🐝🖥️

### Your macro keeps farming. You keep playing.

<img width="1568" height="588" alt="Two screens: you play a racing game on one while the macro farms on the other" src="https://github.com/user-attachments/assets/826f23ed-a256-4311-ba4a-ba3e10da4998" />

Every macro has the same problem: it steals your mouse, and your PC is stuck until it's done.

**SecondDesktop fixes that.** Windows has a hidden second desktop built in. This opens it in a window, so your macro gets its own mouse and you get yours back.

🎮 **Play** something else while it farms  
🖱️ **Two mice**, so nobody fights over yours  
🎯 **Shift Lock works**, so you can play Roblox inside it yourself  
⚡ **One click to open**, right from your desktop  
🔍 **One code file** you can read yourself  
🔒 **No internet code**, no saved passwords, no auto-update  

> **Early version ⚠️** Made and tested on one Windows 11 PC. An older version ran a macro for 4 hours. This one has a new mouse lock and installer, and has **not had a long run yet**. Try it for 10 minutes before you leave it.

## 🚀 Get started

**You need:** Windows 11 Pro (other versions may not work) and your Windows **password**. A PIN won't work.

1. Press **Code → Download ZIP**, then right-click the file and choose **Extract All**
2. Open the new folder, double-click `INSTALL` and wait for **DONE!**
3. Click **Second Desktop** on your desktop and press **Yes**. Windows asks for administrator approval once
4. Type your Windows password in the Windows box
5. Close Roblox and your macro on the normal desktop, then open both inside the new one

Now start the macro, and go play. 🎉

Did Windows show a warning? Read the code first. If you're happy with it, choose **Run**, or **More info → Run anyway**.

## 🛠️ Something wrong?

| Problem | Try this |
|---|---|
| Black screen | Wait 2 minutes the first time |
| "Your credentials did not work" | See below |
| "Mouse lock is not ready" | Wait 10 seconds. Still there? Open **Second Desktop** once **inside** desktop 2 |
| The mouse got free after Shift | Press Shift again |
| The macro is slow | Set **Graphics Quality** in Roblox to 1 |
| Search is empty inside | Open **Find programs** in the Start menu |
| Copy and paste doesn't work | Tick **Copy and paste between desktops**, then connect again |
| Discord won't open inside | Use it on your normal desktop |
| "Not connected. Code ..." | Open an issue with that text |

### "Your credentials did not work"

Don't keep guessing, because Windows can lock you out for a while.

1. **Settings → Accounts → Sign-in options**: turn off "only allow Windows Hello sign-in for Microsoft accounts on this device"
2. Press **Windows + L → Sign-in options → the key icon** and sign in once with your **password**
3. Try SecondDesktop again

This makes your PC a little less safe, because your password works too and not only your PIN. Use a strong password. You can turn the setting back on later.

## 🎯 Play inside it

- **Shift Lock** in Roblox locks the mouse, so the camera turns all the way around
- **Hold the right mouse button** to turn the camera
- **F8** keeps the mouse inside the window. **F8, Esc or Alt + Tab** lets it out
- **Want a smoother picture?** Run `TURN_ON` in the `Smoothness` folder. It changes a Windows setting that allows up to 60 pictures a second instead of 30, and needs a restart. It doesn't help on every PC, and it may slow your macro down. `TURN_OFF` undoes it

## 💡 Good to know

- Put other windows on top if you like. The minimize button sends it behind them
- Don't close the window or press **Windows + D** while the macro runs
- Use **Close desktop 2**, not Shut down. If you press Shut down inside by mistake, press **Cancel** when Windows asks
- Your PC stays awake while it's connected, but the screen can still turn off
- Play something that isn't Roblox on your normal desktop
- Only one second desktop can be open at a time

## 🧹 Remove it

1. Press **Close desktop 2** and close the window
2. Run `UNINSTALL`
3. Used Smoothness? Run `TURN_OFF` in that folder and restart
4. Turn the Windows Hello setting back on if you changed it

## 🔒 Stay safe

Only download this from this page. Never send your password to anyone, and don't post pictures that show your name or email.

**What it changes on your PC:** it turns on Windows' extra desktop, adds its icons, and adds a task called "Second Desktop mouse helper" without a schedule. The helper moves the mouse on desktop 2. While the window is in front, the program checks Shift, Esc, F8 and the mouse for the lock. It never saves or sends what you press. `UNINSTALL` removes it all.

Use it at your own risk, and follow the rules of the games you play. This project is not affiliated with Roblox, Bee Swarm Simulator, Revolution Macro or Microsoft.

## ❤️ Thanks

[MultiSeat](https://github.com/neezie1/MultiSeat) showed how Windows opens the extra desktop. The code here was written with help from Claude.

Did it work for you? Leave a ⭐ and tell us which Windows version you have. It helps the next person!

[MIT license](LICENSE)
