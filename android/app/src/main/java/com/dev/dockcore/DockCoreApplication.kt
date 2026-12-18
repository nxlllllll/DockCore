package com.dev.dockcore

import android.app.Application
import android.content.Context
import coil3.ImageLoader
import coil3.SingletonImageLoader
import coil3.network.ktor3.KtorNetworkFetcherFactory
import coil3.svg.SvgDecoder
import com.dev.dockcore.data.network.RemoteAssets
import com.dev.dockcore.data.network.networkModule
import io.ktor.client.HttpClient
import org.koin.android.ext.android.getKoin
import org.koin.android.ext.koin.androidContext
import org.koin.core.Koin
import org.koin.core.context.startKoin
import org.koin.core.qualifier.qualifier

class DockCoreApplication : Application(), SingletonImageLoader.Factory {
    override fun onCreate() {
        super.onCreate()
        startKoin {
            androidContext(this@DockCoreApplication)
            modules(networkModule(apiBaseUrl = BuildConfig.API_BASE_URL))
        }
    }

    override fun newImageLoader(context: Context): ImageLoader =
        getKoin().createImageLoader(context = context)
}

internal fun Koin.createImageLoader(context: Context): ImageLoader {
    val client: HttpClient = get(qualifier = qualifier<RemoteAssets>())
    return ImageLoader.Builder(context).components {
        add(KtorNetworkFetcherFactory(httpClient = { client }))
        add(SvgDecoder.Factory())
    }.build()
}
