using QRCoder;
namespace ClinicaWeb.Negocio;
public static class QrServicio
{
    // El QR contiene una URL con un identificador aleatorio, jamás una cédula ni una nota médica.
    public static byte[] Generar(string url){using var generador=new QRCodeGenerator();using var datos=generador.CreateQrCode(url,QRCodeGenerator.ECCLevel.Q);using var qr=new PngByteQRCode(datos);return qr.GetGraphic(8);}
}
