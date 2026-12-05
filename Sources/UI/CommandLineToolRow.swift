import SwiftUI

/// 设置「快捷键 → 自动化」里的命令行工具:安装或卸载 `lyleclip` 命令。
struct CommandLineToolRow: View {
    @State private var model: CommandLineToolModel

    init(installer: CLIInstaller) {
        self.init(model: CommandLineToolModel(installer: installer))
    }

    init(model: CommandLineToolModel) {
        _model = State(initialValue: model)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Text("Command Line Tool")
                Spacer()
                actionButton
            }
            Text("Search, read, add and copy clips from Terminal and scripts with the lyleclip command.")
                .foregroundStyle(.secondary)
            note
        }
        .font(.footnote)
    }

    @ViewBuilder private var actionButton: some View {
        switch model.status {
        case .installed: Button("Uninstall") { model.toggle() }
        case .notInstalled, .pointsElsewhere: Button("Install") { model.toggle() }
        case .occupied: EmptyView()
        }
    }

    /// 装好了告诉用户怎么用;没装成或位置被占用,说明原因与下一步。
    @ViewBuilder private var note: some View {
        switch model.problem {
        case .occupied:
            Text("A different file named lyleclip is already in ~/.local/bin, so LyleClip left it alone.")
                .foregroundStyle(.orange)
        case .runningFromQuarantine:
            Text("Move LyleClip to your Applications folder and open it from there, then try again.")
                .foregroundStyle(.orange)
        case .systemError:
            Text("Couldn't change ~/.local/bin/lyleclip. Check that the folder can be written to, then try again.")
                .foregroundStyle(.orange)
        case nil:
            if model.status == .installed {
                Text("Installed in ~/.local/bin. If Terminal can't find lyleclip, add that folder to your PATH. Run lyleclip --help to see what it can do.")
                    .foregroundStyle(.secondary)
            }
        }
    }
}
