package com.dev.dockcore.sdui.enums

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
enum class SduiTone {
    @SerialName("neutral")
    Neutral,

    @SerialName("accent")
    Accent,

    @SerialName("ok")
    Ok,

    @SerialName("warn")
    Warn,

    @SerialName("error")
    Error,
}
