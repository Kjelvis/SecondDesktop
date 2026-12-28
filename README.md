# SecondDesktop 🐝🖥️

<img width="1600" height="840" alt="SecondDesktop Front github picture" src="https://github.com/user-attachments/assets/b65ad7a8-741f-4d9d-8b08-78deef002396" />

Run your Roblox macro on a second Windows desktop, and play another game at the same time.

A normal macro takes over your mouse and keyboard. SecondDesktop opens the extra desktop that is **already built into Windows**, in its own window. The macro uses the mouse in there, and you keep yours.

Norsk guide: [LES_MEG.txt](LES_MEG.txt)

> **Early version ⚠️** Ran for hours on one Windows 11 PC. Copy and paste, staying awake and the new minimize button are **not tested yet**. Try it yourself before you leave it running.

## What it does and doesn't do

- About 350 lines of code in one file: [SecondDesktop.cs](SecondDesktop.cs)
- No internet code, no saved passwords, no auto-update
- You build it on your own PC with the compiler that comes with Windows
- Needs administrator approval once, to turn on Windows "child sessions"

## You need

- Windows 11 Pro is recommended. Other versions may not work
- The **password** of your Windows account. A PIN does not work here

## Start

1. Press **Code → Download ZIP**, then right-click the file and choose **Extract All**
2. Double-click `1_BUILD.bat` and wait for **DONE!**
3. Open `SecondDesktop.exe` and press **Yes**
4. Type your Windows password in the Windows box
5. Close Roblox and your macro on the normal desktop, then open both inside the new one

If Windows shows a warning, read the code first. If you are happy with it, choose **More info → Run anyway**.

## Problems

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

## Good to know

- You can put other windows on top. The minimize button sends it behind your other windows
- Don't close the window or use **Windows + D** while the macro runs
- The PC stays awake while it is connected, but the screen can still turn off
- Play something that isn't Roblox on your normal desktop
- Only one second desktop can be open at a time

## Remove it

1. Press **Close desktop 2** and close the window
2. Run `TURN_OFF.bat`
3. Turn the Windows Hello setting back on if you changed it
4. Delete the folder

## Safety

Only download this from this page. Never send your password to anyone, and don't post pictures that show your name or email.

Use it at your own risk, and follow the rules of the games you play. This project is not affiliated with Roblox, Bee Swarm Simulator, Revolution Macro or Microsoft.

## Thanks

[MultiSeat](https://github.com/neezie1/MultiSeat) showed how Windows opens the extra desktop. The code here was written with help from Claude.

## License

[MIT](LICENSE)
