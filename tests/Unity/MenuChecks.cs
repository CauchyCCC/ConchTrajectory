using System;
using System.Collections;
using System.IO;
using BepInEx;
using TeamCherry.Localization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace ConchTrajectory.Lab;

public sealed partial class Lab
{
    private IEnumerator MenuCheck()
    {
        var plugin = Plugin.Instance ?? throw new Exception("Plugin not loaded");
        CheckUpgrade();
        PadCheck(plugin);
        var ui = UIManager.instance;
        var events = ui.eventSystem;
        var screen = ui.pauseMenuScreen;
        var options = screen.GetComponentsInChildren<PauseMenuButton>(true);
        var entryAbove = Array.Find(options, x => x.pauseButtonType == PauseMenuButton.PauseButtonType.Options);
        var entryBelow = Array.Find(options, x => x.pauseButtonType == PauseMenuButton.PauseButtonType.Quit);
        var canvas = screen.GetComponentInParent<Canvas>(true);
        var gm = GameManager.SilentInstance;
        Write($"MENU gm.ui={gm.ui} events={events.name} canvas={canvas.renderMode} cam={canvas.worldCamera} lang={TeamCherry.Localization.Language.CurrentLanguage()}");
        yield return new WaitForSecondsRealtime(1.5f);
        var group = ui.mainMenuScreen;
        if (group) group.gameObject.SetActive(false);
        yield return ui.ShowMenu(ui.gameOptionsMenuScreen);
        yield return new WaitForSecondsRealtime(.5f);
        Screenshot(canvas,"options");
        ui.HideMenuInstant(ui.gameOptionsMenuScreen);
        // This is the real pause UI in the isolated title-scene player. No save slot is opened.
        var previousState = ui.uiState;
        var wasAllowed = gm.inputHandler.PauseAllowed;
        ui.uiState = GlobalEnums.UIState.PAUSED;
        gm.inputHandler.AllowPause();
        Time.timeScale = 0;
        yield return ui.ShowMenu(screen);
        yield return new WaitForSecondsRealtime(.7f);
        Write($"MENU active={screen.gameObject.activeInHierarchy} fade={ui.IsFadingMenu} options={entryAbove} nav={entryAbove.navigation.selectOnDown} sel={events.currentSelectedGameObject} alpha={screen.ScreenCanvasGroup.alpha} menu={plugin.Menu != null}");
        Screenshot(canvas,"pause");
        var entry=entryAbove.navigation.selectOnDown as MenuRow;
        Check(entry && entry.navigation.selectOnUp==entryAbove && entry.navigation.selectOnDown==entryBelow && entryBelow.navigation.selectOnUp==entry, "pause neighbours");
        GameObject Selected() => events.currentSelectedGameObject;
        void Move(MoveDirection dir) => ExecuteEvents.Execute(Selected(),new AxisEventData(events){moveDir=dir},ExecuteEvents.moveHandler);
        void Submit() => ExecuteEvents.Execute(Selected(),new BaseEventData(events),ExecuteEvents.submitHandler);
        void Back() => ExecuteEvents.Execute(Selected(),new BaseEventData(events),ExecuteEvents.cancelHandler);
        events.SetSelectedGameObject(entryAbove.gameObject);
        Move(MoveDirection.Down);
        Check(Selected() == entry!.gameObject, "entry selected");
        yield return new WaitForSecondsRealtime(.4f);
        Screenshot(canvas,"entry");
        Submit();
        yield return new WaitForSecondsRealtime(.35f);
        Write($"MENU Open={plugin.Menu?.Open} selected={Selected()}");
        Check(plugin.Menu?.Open == true,"open menu");
        Check(!gm.inputHandler.PauseAllowed, "pause guarded");
        var s = plugin.Settings;
        int Current() => Selected().GetComponent<MenuRow>().Index;
        void Choose(int target)
        {
            for (int i=0; i<10 && Current()!=target; ++i) Move(MoveDirection.Down);
            Check(Current()==target,"navigation to row "+target);
        }
        Check(!s.AimEnabled.Value && s.Original.Color.Value == s.Returned.Color.Value,
            "aim defaults off, styles initially equal");
        Screenshot(canvas,"home");
        var menu = plugin.Menu!;
        menu.Localize(LanguageCode.EN);
        Check(Selected().GetComponent<MenuRow>().Label.text.Trim() == "Enemy paths", "English game options");
        Screenshot(canvas,"home-en");
        menu.Localize(Language.CurrentLanguage());
        Move(MoveDirection.Right);
        Check(!s.Enabled.Value, "disable in menu");
        Move(MoveDirection.Left);
        Check(s.Enabled.Value, "enable in menu");
        Choose(1);
        Submit();
        yield return new WaitForSecondsRealtime(.3f);
        Screenshot(canvas,"appearance");
        menu.Localize(LanguageCode.EN);
        Screenshot(canvas,"appearance-en");
        menu.Localize(Language.CurrentLanguage());
        Check(s.Original.Fade == .80f && s.Returned.Fade == .80f && s.Cutter.FadeStrength == null, "fade defaults");
        Choose(6);
        yield return new WaitForSecondsRealtime(.25f);
        Screenshot(canvas,"fade");
        menu.Localize(LanguageCode.EN);
        Check(Selected().GetComponent<MenuRow>().Label.text.Trim() == "Distance fade", "English fade label");
        Screenshot(canvas,"fade-en");
        menu.Localize(Language.CurrentLanguage());
        for (int i = 0; i < 18; ++i) Move(MoveDirection.Left);
        Check(s.Original.Fade == 0f && s.Returned.Fade == .80f, "uniform opacity for original only");
        for (int i = 0; i < 21; ++i) Move(MoveDirection.Right);
        Check(s.Original.Fade == 1f, "maximum fade");
        Move(MoveDirection.Left);
        Choose(0);
        Move(MoveDirection.Right);
        Submit();
        yield return new WaitForSecondsRealtime(.2f);
        Screenshot(canvas,"rgb");
        Move(MoveDirection.Left);
        Check(s.Original.Color.Value == "#9ADCFF", "RGB channel step");
        Back();
        yield return null;
        for(int n=0;n<5;n++) { Move(MoveDirection.Down); Move(MoveDirection.Right); }
        Check(Math.Abs(s.Original.Width.Value-.070f)<.0001f && Math.Abs(s.Original.Opacity.Value-.69f)<.0001f &&
            Math.Abs(s.Original.DotRadius.Value-.117f)<.0001f && Math.Abs(s.Original.Dash.Value-.35f)<.0001f &&
            Math.Abs(s.Original.Gap.Value-.21f)<.0001f,"appearance controls");
        plugin.Config.Reload();
        Check(s.Original.Color.Value == "#9ADCFF" && Math.Abs(s.Original.Width.Value-.070f)<.0001f, "appearance persisted");
        Check(s.Returned.Color.Value=="#85FFE1" && Math.Abs(s.Returned.Width.Value-.065f)<.0001f,
            "original changes are independent");
        Back();
        yield return null;
        Check(Current()==1,"focus original");
        Choose(2); Submit();
        yield return null;
        Choose(7); Submit();
        yield return null;
        Check(s.Returned.Color.Value=="#85FFE1","copy confirmation");
        Submit();
        yield return null;
        Check(s.Returned.Color.Value=="#9ADCFF" && s.Returned.Width.Value==s.Original.Width.Value &&
            s.Returned.Fade == .95f && s.Original.Fade == .95f,
            "copy all style values");
        Choose(0);
        for(int i=0;i<5;i++) Move(MoveDirection.Right);
        for(int i=1;i<=6;i++) { Choose(i); Move(MoveDirection.Left); }
        plugin.Config.Reload();
        Check(s.Returned.Fade == .90f && s.Original.Fade == .95f, "fade independent after reload");
        Check(s.Original.Color.Value=="#9ADCFF" && s.Returned.Color.Value=="#FF8376" &&
            Math.Abs(s.Returned.Opacity.Value-.68f)<.0001f && Math.Abs(s.Returned.Width.Value-.065f)<.0001f &&
            Math.Abs(s.Returned.DotRadius.Value-.112f)<.0001f && Math.Abs(s.Returned.Dash.Value-.34f)<.0001f &&
            Math.Abs(s.Returned.Gap.Value-.20f)<.0001f,"independent deflected appearance");
        Choose(0);
        yield return new WaitForSecondsRealtime(.3f);
        Screenshot(canvas,"returned");
        Back(); yield return null;
        Choose(3); Move(MoveDirection.Right);
        Check(s.AimEnabled.Value && s.Enabled.Value && plugin.ToolDrawing?.Visible!=true,"toggle aim while paused");
        Choose(4); Submit(); yield return null;
        Choose(6);
        Check(Selected().GetComponent<MenuRow>().Label.text.Trim() is "恢复默认外观" or "Reset appearance",
            "tool has no distance fade row");
        Choose(2); Move(MoveDirection.Left);
        Check(Math.Abs(s.Cutter.Width.Value-.06f)<.0001f && Math.Abs(s.Original.Width.Value-.070f)<.0001f,
            "tool has separate appearance");
        yield return new WaitForSecondsRealtime(.3f);
        Screenshot(canvas,"cutter");
        Back(); yield return null;
        Choose(3);
        yield return new WaitForSecondsRealtime(.3f);
        Screenshot(canvas,"profiles");
        Move(MoveDirection.Left);
        Check(!s.AimEnabled.Value && s.Enabled.Value, "tool off independently");
        Write("MENU appearance and RGB saved at time scale zero. Three independent profiles and copy OK");
        Choose(5);
        Submit();
        yield return new WaitForSecondsRealtime(.2f);
        Screenshot(canvas,"keys");
        menu.Localize(LanguageCode.EN);
        Check(Selected().GetComponent<MenuRow>().Label.text.Contains("Keyboard"), "English shortcuts");
        Screenshot(canvas,"keys-en");
        menu.Localize(Language.CurrentLanguage());
        int captureIndex = Selected().GetComponent<MenuRow>().Index;
        Check(captureIndex == 0,"keyboard row");
        var originalKeyboard = Keyboard.current;
        var originalPad = Gamepad.current;
        var keyboard = InputSystem.AddDevice<Keyboard>("CT-Menu-Keyboard");
        var pad = InputSystem.AddDevice<Gamepad>("CT-Menu-Gamepad");
        void KeyEvent(params Key[] keys)
        {
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
            InputSystem.Update();
        }
        void PadEvent(GamepadButton? button)
        {
            var state = new GamepadState();
            if (button.HasValue) state = state.WithButton(button.Value);
            pad.MakeCurrent();
            InputSystem.QueueStateEvent(pad,state);
            InputSystem.Update();
        }
        try
        {
            Submit();
            yield return null; yield return null;
            Check(plugin.Menu!.Capturing, "recording keyboard");
            yield return new WaitForSecondsRealtime(.35f);
            Check(plugin.Menu!.Capturing, "idle keyboard recorder");
            Move(MoveDirection.Down);
            Check(Selected().GetComponent<MenuRow>().Index == 0,"focus locked");
            KeyEvent(Key.F9);
            yield return null;
            KeyEvent();
            Check(!plugin.Menu.Capturing && s.AimKey.Value == Key.F7,"duplicate rejected");
            Submit();
            yield return null; yield return null;
            KeyEvent(Key.Escape);
            yield return null;
            KeyEvent();
            Check(!plugin.Menu.Capturing && s.AimKey.Value == Key.F7 && plugin.Menu.Open, "cancel capture");
            Submit();
            yield return null; yield return null;
            KeyEvent(Key.F6);
            yield return null;
            KeyEvent();
            Check(!plugin.Menu.Capturing && s.AimKey.Value == Key.F6,"keyboard rebound");
            Move(MoveDirection.Down);
            Submit();
            yield return null; yield return null;
            KeyEvent(Key.Backspace);
            yield return null;
            KeyEvent();
            Check(s.ToggleKey.Value == Key.None, "keyboard cleared");
            Choose(3);
            Move(MoveDirection.Right);
            Check(s.AimPad.Value == PadBinding.R3,"skip double and hold in selector");
            Move(MoveDirection.Left);
            Move(MoveDirection.Left);
            Check(s.AimPad.Value == PadBinding.None,"disable via selector");
            Move(MoveDirection.Right);
            Check(s.AimPad.Value == PadBinding.L3, "restore tap via selector");
            Submit();
            yield return null; yield return null;
            PadEvent(GamepadButton.RightStick);
            yield return null;
            PadEvent(null);
            yield return null;
            yield return new WaitForSecondsRealtime(.35f);
            Check(s.AimPad.Value == PadBinding.R3 && !plugin.Menu.Capturing,"gamepad single rebound");
            Choose(4);
            Submit();
            yield return null; yield return null;
            for(int tap=0;tap<2;tap++)
            {
                PadEvent(GamepadButton.RightStick);
                yield return null;
                PadEvent(null);
                yield return null;
            }
            Check(s.TogglePad.Value==PadBinding.DoubleR3 && !menu.Capturing,"gamepad double rebound");
            Choose(5);
            Submit();
            yield return null; yield return null;
            PadEvent(GamepadButton.RightShoulder);
            yield return new WaitForSecondsRealtime(.75f);
            PadEvent(null);
            yield return null;
            Check(s.ReloadPad.Value == PadBinding.HoldRB && !plugin.Menu.Capturing, "hold rebound");
            plugin.Config.Reload();
            Check(s.AimPad.Value==PadBinding.R3 && s.TogglePad.Value == PadBinding.DoubleR3 && s.AimKey.Value == Key.F6 &&
                s.ToggleKey.Value == Key.None && s.ReloadPad.Value == PadBinding.HoldRB, "remaps persisted");
            Write("REBIND keyboard / single + double + hold persisted, conflict rejected, unbound key saved");
            Choose(6);
            Submit();
            yield return null;
            Check(s.AimKey.Value == Key.F6, "reset needs confirmation");
            Submit();
            yield return null;
            Check(s.ToggleKey.Value == Key.F8 && s.ReloadKey.Value == Key.F9 && s.AimKey.Value==Key.F7 &&
                s.TogglePad.Value == PadBinding.DoubleL3 && s.AimPad.Value==PadBinding.L3 &&
                s.ReloadPad.Value == PadBinding.HoldL3, "defaults restored");
            // Send state only to the in-process virtual gamepad. Let the game's normal
            // InControl update and Unity EventSystem dispatch these inputs end to end.
            IEnumerator Tap(GamepadButton button)
            {
                InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(pad,new GamepadState());
                yield return null;
                yield return null;
                Write($"NATIVE {button} active={events.currentInputModule?.GetType().Name} selection={Selected()} paused={ui.uiState} menu={menu.Open}");
            }
            gm.inputHandler.StartUIInput();
            yield return new WaitForSecondsRealtime(.15f);
            yield return Tap(GamepadButton.DpadUp);
            Check(Selected().GetComponent<MenuRow>().Index == 5, "native pad move up");
            yield return Tap(GamepadButton.DpadRight);
            Check(s.ReloadPad.Value == PadBinding.R3,"native pad horizontal selection");
            yield return Tap(GamepadButton.DpadLeft);
            Check(s.ReloadPad.Value == PadBinding.HoldL3,"native pad restore");
            yield return Tap(GamepadButton.East);
            Check(menu.Open && Selected().GetComponent<MenuRow>().Index == 5,"native pad back");
            yield return Tap(GamepadButton.South);
            Check(menu.Open && Selected().GetComponent<MenuRow>().Index == 0,"native pad confirm");
            yield return Tap(GamepadButton.Start);
            Check(menu.Open && Selected().GetComponent<MenuRow>().Index == 5 && !gm.inputHandler.PauseAllowed, "Start goes up one page");
            yield return Tap(GamepadButton.South);
            Check(menu.Open && Selected().GetComponent<MenuRow>().Index == 0,"native pad re-entry");
            yield return Tap(GamepadButton.LeftStick);
            Check(s.Enabled.Value, "no toggle while paused");
            yield return Tap(GamepadButton.South);
            Check(menu.Capturing, "record with a gamepad");
            yield return Tap(GamepadButton.Start);
            Check(!menu.Capturing && menu.Open && Selected().GetComponent<MenuRow>().Index == 0, "cancel recording, keep settings open");
            Write("MENU native D-pad / submit / cancel / pause OK");
        }
        finally
        {
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(pad);
            originalKeyboard?.MakeCurrent();
            originalPad?.MakeCurrent();
        }
        Back();
        yield return null;
        Choose(1); Submit(); yield return null;
        Choose(7);
        Submit();
        yield return null;
        Check(s.Original.Color.Value == "#9ADCFF", "appearance reset requires confirmation");
        Submit();
        yield return null;
        Check(s.Original.Color.Value == "#85FFE1" && Math.Abs(s.Original.Width.Value-.065f) < .0001f, "appearance reset");
        Check(s.Returned.Color.Value=="#FF8376","reset should not touch the deflected profile");
        Check(s.Original.Fade == .80f && s.Returned.Fade == .90f && s.Cutter.Fade == 0f, "reset only original fade");
        Write("MENU distance fade 0 to 100%, copy, independent save and reset OK");
        Back();
        Write("MENU resets OK");

        yield return null;
        Back();
        Write($"MENU immediate open={plugin.Menu!.Open} sel={Selected()}");
        yield return new WaitForSecondsRealtime(.35f);
        yield return null;
        Write($"MENU back open={plugin.Menu!.Open} sel={Selected()} active={entry.isActiveAndEnabled} selected compare={Selected()==entry.gameObject}");
        Screenshot(canvas,"closed");
        Check(!plugin.Menu!.Open && Selected() == entry.gameObject, "return to entry");
        Check(gm.inputHandler.PauseAllowed,"pause guard restored");
        Move(MoveDirection.Down);
        Check(Selected()==entryBelow.gameObject, "down to quit");
        Move(MoveDirection.Up);
        Check(Selected()==entry.gameObject,"up to entry");
        ui.HideMenuInstant(screen);
        yield return null;
        yield return ui.ShowMenu(screen);
        yield return new WaitForSecondsRealtime(.3f);
        Check(screen.GetComponentsInChildren<MenuRow>().Length==1, "only one mod entry after reopen");
        entryAbove.Select();
        Move(MoveDirection.Down);
        Submit();
        yield return null;
        Check(plugin.Menu.Open,"reopen");
        ui.HideMenuInstant(screen);
        yield return null;
        Check(!plugin.Menu.Open && gm.inputHandler.PauseAllowed, "external close");
        ui.uiState = previousState;
        if (!wasAllowed) gm.inputHandler.PreventPause();
        Time.timeScale = 1;
    }

    private void Screenshot(Canvas canvas,string name)
    {
        var camera = canvas.worldCamera;
        if(!camera) return;
        Canvas.ForceUpdateCanvases();
        int w = 1280, h = 720;
        var previous = RenderTexture.active;
        var before = camera.targetTexture;
        var target = RenderTexture.GetTemporary(w,h,24);
        var tex = new Texture2D(w,h,TextureFormat.RGB24,false);
        try
        {
            camera.targetTexture = target;
            Canvas.ForceUpdateCanvases();
            RenderTexture.active = target;
            GL.Clear(true,true,Color.black);
            camera.Render();
            RenderTexture.active = target;
            tex.ReadPixels(new Rect(0,0,w,h),0,0);
            File.WriteAllBytes(Path.Combine(Paths.BepInExRootPath, name+".jpg"),tex.EncodeToJPG(91));
        }
        finally
        {
            camera.targetTexture = before;
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Destroy(tex);
        }
    }
}
