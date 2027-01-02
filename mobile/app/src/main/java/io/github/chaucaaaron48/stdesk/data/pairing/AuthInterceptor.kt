package io.github.chaucaaaron48.stdesk.data.pairing

import okhttp3.Interceptor
import okhttp3.Response

/**
 * Añade `Authorization: Bearer <token>` a lo que va al PC emparejado: el WebSocket, las
 * carátulas y el vídeo usan el mismo OkHttpClient, así que basta con ponerlo aquí.
 *
 * Solo se añade si la petición va a la dirección emparejada: el token nunca sale hacia otro
 * sitio. Y como [PinnedTrustManager] ya ha comprobado el certificado antes de enviar nada, el
 * token tampoco llega a un equipo que se haga pasar por el PC.
 */
class AuthInterceptor(private val store: PairingStore) : Interceptor {

    override fun intercept(chain: Interceptor.Chain): Response {
        val request = chain.request()
        val server = store.load()
        val isToPairedServer = server != null && "${request.url.host}:${request.url.port}" == server.address

        if (!isToPairedServer || request.header(HEADER) != null) return chain.proceed(request)

        return chain.proceed(request.newBuilder().header(HEADER, "Bearer ${server.token}").build())
    }

    private companion object {
        const val HEADER = "Authorization"
    }
}
