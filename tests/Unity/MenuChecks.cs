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
        Screenshot(canvas,"appearance");
        var menu = plugin.Menu!;
        menu.Localize(LanguageCode.EN);
        Check(Selected().GetComponent<MenuRow>().Label.text.Trim() == "Show paths", "English game options");
        Screenshot(canvas,"appearance-en");
        menu.Localize(Language.CurrentLanguage());
        Move(MoveDirection.Right);
        Check(!s.Enabled.Value, "disable in menu");
        Move(MoveDirection.Left);
        Check(s.Enabled.Value, "enable in menu");
        Move(MoveDirection.Down);
        Move(MoveDirection.Right);
        Submit();
        yield return new WaitForSecondsRealtime(.2f);
        Screenshot(canvas,"rgb");
        Move(MoveDirection.Left);
        Check(s.Color.Value == "#9ADCFF", "RGB channel step");
        Back();
        yield return null;
        for(int n=0;n<5;n++) { Move(MoveDirection.Down); Move(MoveDirection.Right); }
        Check(Math.Abs(s.Width.Value-.070f)<.0001f && Math.Abs(s.Opacity.Value-.69f)<.0001f &&
            Math.Abs(s.DotRadius.Value-.117f)<.0001f && Math.Abs(s.Dash.Value-.35f)<.0001f &&
            Math.Abs(s.Gap.Value-.21f)<.0001f,"appearance controls");
        plugin.Config.Reload();
        Check(s.Color.Value == "#9ADCFF" && Math.Abs(s.Width.Value-.070f)<.0001f, "appearance persisted");
        Write("MENU appearance and RGB persisted at time scale zero");
        Move(MoveDirection.Down);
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
            Check(!plugin.Menu.Capturing && s.ToggleKey.Value == Key.F8,"duplicate rejected");
            Submit();
            yield return null; yield return null;
            KeyEvent(Key.Escape);
            yield return null;
            KeyEvent();
            Check(!plugin.Menu.Capturing && s.ToggleKey.Value == Key.F8 && plugin.Menu.Open, "cancel capture");
            Submit();
            yield return null; yield return null;
            KeyEvent(Key.F6);
            yield return null;
            KeyEvent();
            Check(!plugin.Menu.Capturing && s.ToggleKey.Value == Key.F6,"keyboard rebound");
            Move(MoveDirection.Down);
            Submit();
            yield return null; yield return null;
            KeyEvent(Key.Backspace);
            yield return null;
            KeyEvent();
            Check(s.ReloadKey.Value == Key.None, "keyboard cleared");
            Move(MoveDirection.Down);
            Move(MoveDirection.Right);
            Check(s.TogglePad.Value == PadBinding.R3,"skip duplicate hold in selector");
            Move(MoveDirection.Left);
            Move(MoveDirection.Left);
            Check(s.TogglePad.Value == PadBinding.None,"disable via selector");
            Move(MoveDirection.Right);
            Check(s.TogglePad.Value == PadBinding.L3, "restore tap via selector");
            Submit();
            yield return null; yield return null;
            PadEvent(GamepadButton.RightStick);
            yield return null;
            PadEvent(null);
            yield return null;
            Write($"REBIND captured={s.TogglePad.Value}, source={Pad.Current?.GetType().Name}, listening={plugin.Menu.Capturing}");
            Check(s.TogglePad.Value == PadBinding.R3 && !plugin.Menu.Capturing,"gamepad rebound");
            Move(MoveDirection.Down);
            Submit();
            yield return null; yield return null;
            PadEvent(GamepadButton.RightShoulder);
            yield return new WaitForSecondsRealtime(.75f);
            PadEvent(null);
            yield return null;
            Check(s.ReloadPad.Value == PadBinding.HoldRB && !plugin.Menu.Capturing, "hold rebound");
            plugin.Config.Reload();
            Check(s.TogglePad.Value == PadBinding.R3 && s.ToggleKey.Value == Key.F6 &&
                s.ReloadKey.Value == Key.None && s.ReloadPad.Value == PadBinding.HoldRB, "remaps persisted");
            Write("REBIND keyboard / gamepad tap + hold persisted, conflict rejected, unbound key saved");
            Move(MoveDirection.Down);
            Submit();
            yield return null;
            Check(s.ToggleKey.Value == Key.F6, "reset needs confirmation");
            Submit();
            yield return null;
            Check(s.ToggleKey.Value == Key.F8 && s.ReloadKey.Value == Key.F9 &&
                s.TogglePad.Value == PadBinding.L3 && s.ReloadPad.Value == PadBinding.HoldL3, "defaults restored");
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
            Check(Selected().GetComponent<MenuRow>().Index == 3, "native pad move up");
            yield return Tap(GamepadButton.DpadRight);
            Check(s.ReloadPad.Value == PadBinding.R3,"native pad horizontal selection");
            yield return Tap(GamepadButton.DpadLeft);
            Check(s.ReloadPad.Value == PadBinding.HoldL3,"native pad restore");
            yield return Tap(GamepadButton.East);
            Check(menu.Open && Selected().GetComponent<MenuRow>().Index == 7,"native pad back");
            yield return Tap(GamepadButton.South);
            Check(menu.Open && Selected().GetComponent<MenuRow>().Index == 0,"native pad confirm");
            yield return Tap(GamepadButton.Start);
            Check(menu.Open && Selected().GetComponent<MenuRow>().Index == 7 && !gm.inputHandler.PauseAllowed, "Start goes up one page");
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
        Move(MoveDirection.Down);
        Submit();
        yield return null;
        Check(s.Color.Value == "#9ADCFF", "appearance reset requires confirmation");
        Submit();
        yield return null;
        Check(s.Color.Value == "#85FFE1" && Math.Abs(s.Width.Value-.065f) < .0001f, "appearance reset");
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
