from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src" / "QandilW" / "Assets" / "qandil-android-launcher.webp"
OUTPUTS = (
    ROOT / "src" / "QandilW" / "Assets" / "Qandil-W.ico",
    ROOT / "src" / "QandilW.WinUI" / "Assets" / "Qandil-W.ico",
)
ICON_SIZES = (16, 24, 32, 48, 64, 128, 256)


def main() -> None:
    if not SOURCE.is_file():
        raise FileNotFoundError(
            "The official Android launcher artwork is missing: " + str(SOURCE)
        )

    with Image.open(SOURCE) as source:
        source.load()
        if source.width != source.height:
            raise ValueError(
                "The Android launcher artwork must be square; "
                f"found {source.width}x{source.height}."
            )

        # Keep the official artwork unchanged; resize only for Windows icon slots.
        artwork = source.convert("RGBA").resize(
            (256, 256),
            Image.Resampling.LANCZOS,
        )

    for output in OUTPUTS:
        output.parent.mkdir(parents=True, exist_ok=True)
        artwork.save(
            output,
            format="ICO",
            sizes=[(size, size) for size in ICON_SIZES],
        )

        with Image.open(output) as generated:
            available_sizes = generated.ico.sizes()
            missing_sizes = {
                (size, size) for size in ICON_SIZES
            } - available_sizes
            if missing_sizes:
                raise RuntimeError(
                    f"{output} is missing ICO sizes: "
                    + ", ".join(
                        f"{width}x{height}"
                        for width, height in sorted(missing_sizes)
                    )
                )

        print(f"Generated {output} with {len(ICON_SIZES)} icon sizes.")


if __name__ == "__main__":
    main()
