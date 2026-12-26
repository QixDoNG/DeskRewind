# Brotli decoder

DeskRewind compiles the managed C# decoder from [google/brotli, commit eb9188788756](https://github.com/google/brotli/tree/eb91887887564007363be8e098a1809bae3967b0/csharp/org/brotli/dec) into Studio. The [MIT license](LICENSE) accompanies the source and is included in the Studio license. The standard dictionary is part of the decoder. No native libraries or network requests are required.

Only the decoder's production .cs files are included. Line endings and trailing whitespace are normalized. Two local changes protect against incomplete or oversized cache entries.

- BitReader.cs treats a zero-byte read in the uncompressed-block copy loop as end-of-stream.
- Decode.cs rejects meta-block output above a cumulative 4 MiB before allocating the ring buffer. This matches the independent output cap in CloudDecoder.cs.

The stream adapter handles this upstream decoder's negative end-of-stream indicator as well as the usual .NET zero return. Desktop list tests include a compressed Unicode sample, a multi-buffer sample, a truncated raw block and an oversized output.
