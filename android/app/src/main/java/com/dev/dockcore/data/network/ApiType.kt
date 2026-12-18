package com.dev.dockcore.data.network

import kotlin.reflect.KClass
import kotlin.reflect.KType
import kotlin.reflect.typeOf

/** Carries the declared type, including generic arguments, across the non-inline client interface. */
internal class ApiType<T> private constructor(val raw: KClass<*>, val type: KType) {
    companion object {
        inline fun <reified T> of(): ApiType<T> = ApiType(raw = T::class, type = typeOf<T>())
    }
}
