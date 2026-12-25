mod app;
mod icons;

use atleyra_linux::{
    desktop::Result,
    install::Installer,
    profile::{Instance, Paths},
    update,
};
use slint::winit_030::winit::{
    event_loop::EventLoop,
    platform::x11::{EventLoopBuilderExtX11, WindowAttributesExtX11, WindowType},
};
use std::env;

#[derive(Clone, Copy, Default)]
enum NativeKind {
    #[default]
    Island,
    Center,
    Output,
    Pointer,
}
thread_local! {static KIND:std::cell::Cell<NativeKind>=const{std::cell::Cell::new(NativeKind::Island)};}
// Slint creates the winit adapter before applying the component's title.
// In particular the pointer must be non-activating from its first mapping.
fn create_window<T>(kind: NativeKind, create: impl FnOnce() -> T) -> T {
    let old = KIND.replace(kind);
    let result = create();
    KIND.set(old);
    result
}

const HELP: &str = "Atleyra для Linux · Melotte
  Atleyra              Открыть чат
  Atleyra --tray       Запустить свёрнутым
  Atleyra --lite       Отключить большие модели и анимацию
  Atleyra --install    Установить для текущего пользователя
  Atleyra --uninstall  Удалить программу, оставив профиль
  Atleyra --version    Показать версию";
fn main() -> Result<()> {
    let args: Vec<_> = env::args().skip(1).collect();
    let has = |key: &str| args.iter().any(|a| a == key);
    if has("--version") {
        // Bound to both the Linux target and this build's variant; checked in update::Release.
        std::hint::black_box(update::MARKER);
        println!(
            "Atleyra{} {} · Linux x86_64",
            if update::LITE { " Lite" } else { "" },
            update::VERSION
        );
        return Ok(());
    }
    if has("--help") || has("-h") {
        println!("{HELP}");
        return Ok(());
    }
    if args.iter().any(|a| {
        !matches!(
            a.as_str(),
            "--tray" | "--lite" | "--install" | "--uninstall"
        )
    }) || ((has("--install") || has("--uninstall")) && args.len() != 1)
    {
        return Err(HELP.into());
    }
    let paths = Paths::from_env()?;
    if has("--install") || has("--uninstall") {
        let installer = Installer::new(&paths, update::LITE);
        if has("--install") {
            installer.install(&env::current_exe()?)?;
            println!("Установлен {}", installer.binary().display());
        } else {
            installer.uninstall()?;
            println!("Atleyra удалена. Профиль сохранён.");
        }
        return Ok(());
    }
    if env::var_os("DISPLAY").is_none() {
        return Err("Для Atleyra нужен сеанс X11 или XWayland.".into());
    }
    let Some(instance) = Instance::claim(&paths)? else {
        return Ok(());
    };
    let compact = has("--tray");
    let mut builder = EventLoop::with_user_event();
    builder.with_x11();
    slint::BackendSelector::new()
        .backend_name("winit".into())
        .with_winit_event_loop_builder(builder)
        .with_winit_window_attributes_hook(move |a| {
            let a = a
                .with_transparent(true)
                .with_resizable(false)
                .with_name("Atleyra", "atleyra");
            match KIND.get() {
                NativeKind::Pointer => a
                    .with_active(false)
                    .with_override_redirect(true)
                    // Keep the new window away from the pointer until the
                    // empty XShape input region is in place.
                    .with_position(slint::winit_030::winit::dpi::PhysicalPosition::new(
                        -16_384, -16_384,
                    ))
                    .with_x11_window_type(vec![WindowType::Tooltip]),
                NativeKind::Output => a
                    .with_resizable(true)
                    .with_inner_size(slint::winit_030::winit::dpi::LogicalSize::new(800, 450)),
                NativeKind::Center => {
                    a.with_inner_size(slint::winit_030::winit::dpi::LogicalSize::new(890, 656))
                }
                NativeKind::Island => a
                    .with_active(!compact)
                    .with_inner_size(slint::winit_030::winit::dpi::LogicalSize::new(394, 604)),
            }
        })
        .select()?;
    app::run(paths, instance, compact, update::LITE || has("--lite"))
}
