namespace YokkoNeko.Runtime.Audio;

public enum AudioBackendKind
{
    SharedWasapi,
    WasapiExclusive,
    Asio,
    Fallback,
    Mobile,
}
