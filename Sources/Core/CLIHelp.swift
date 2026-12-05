import Foundation

enum CLIHelp {
    static let text = """
        lyleclip: search and use your LyleClip clipboard history from the command line.

        Usage:
          lyleclip search [QUERY] [options]   List the clips that match, newest first
          lyleclip get <ID | --latest>        Print one clip
          lyleclip add [TEXT]                 Save text as a clip (reads standard input without TEXT)
          lyleclip copy <ID>                  Put a clip on the system clipboard

        Options:
          -t, --type KIND     Only text, link, code, color, image or file clips
              --since SPAN    Only clips from the last SPAN, such as 30m, 12h, 7d or 2w
          -n, --limit COUNT   Show at most COUNT clips (default \(CLISearch.defaultLimit))
              --latest        Use the newest clip
              --json          Print JSON; errors are JSON on standard error
          -h, --help          Show this help
          -V, --version       Show the version

        Examples:
          lyleclip search invoice --type image --since 7d
          lyleclip get --latest | pbcopy
          echo "a note" | lyleclip add
          lyleclip search deploy --json

        get prints a clip's content as it is. For an image it prints the path of the image file;
        with --json it also gives the text recognized in the image.

        Exit codes: 0 success, 1 failure, 2 wrong usage or unusable input, 3 not found, 4 history unavailable.

        """

    /// 用法错误后的提示行,跟在错误信息后面。
    static let hint = "Try 'lyleclip --help' for usage.\n"
}
