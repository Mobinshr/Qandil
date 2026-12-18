from pathlib import Path
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "src" / "QandilW" / "Assets" / "qandil-android-launcher.webp"
OUTPUT = ROOT / "src" / "QandilW" / "Assets" / "Qandil-W.ico"
ICON_SIZES = (16, 24, 32, 48, 64, 128, 256)


def main() -> None:
    if not SOURCE.is_file():
        raise FileNotFoundError(
            "The official Android launcher artwork is missing: " + str(SOURCE)
        )

    OUTPUT.parent.mkdir(parents=True, exist_ok=True)

    with Image.open(SOURCE) as source:
        source.load()
        if source.width != source.height:
            raise ValueError(
                "The Android launcher artwork must be square; "
                f"found {source.width}x{source.height}."
            )

        # Keep the exact Android artwork; only resize it for Windows icon slots.
        artwork = source.convert("RGBA").resize(
            (256, 256),
            Image.Resampling.LANCZOS,
        )

    artwork.save(
        OUTPUT,
        format="ICO",
        sizes=[(size, size) for size in ICON_SIZES],
    )

    with Image.open(OUTPUT) as generated:
        available_sizes = generated.ico.sizes()
        missing_sizes = {
            (size, size) for size in ICON_SIZES
        } - available_sizes
        if missing_sizes:
            raise RuntimeError(
                "The generated Windows icon is missing sizes: "
                + ", ".join(f"{width}x{height}" for width, height in sorted(missing_sizes))
            )

    print(
        f"Generated {OUTPUT} from the official Android launcher artwork "
        f"with {len(ICON_SIZES)} sizes."
    )


if __name__ == "__main__":
    main()
