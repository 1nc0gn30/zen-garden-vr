# Zen Garden VR

Kyoto Pavilion tranquil VR sanctuary for Meta Quest 3 / 3S (Unity 6, OpenXR Vulkan).

## Build Requirements
- Unity `6000.6.11f1` (Android Build Support + IL2CPP ARM64 + Vulkan)
- Meta Quest 3 / Quest 3S (Android API 32+)

## Optional Release Signing (Environment Variables)
Release keystores and passwords are never stored in this repository. Set these environment variables before running the Unity batch build if you want release-signed APKs:

```bash
export VR_KEYSTORE_PATH=/path/to/your-release.keystore
export VR_KEYSTORE_PASS=your-keystore-password
export VR_KEYALIAS_NAME=your-key-alias
export VR_KEYALIAS_PASS=your-key-password
```

## License & Attribution
100% free and open-access.

Engineered by Neal Frazier Tech ([@1nc0gn30](https://github.com/1nc0gn30)) • [NullAI Platform](https://nullai.tech)
