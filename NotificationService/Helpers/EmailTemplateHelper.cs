using NotificationService.Models;
using OrderService.Entities;

namespace NotificationService.Helpers;

public static class EmailTemplateHelper
{
    public static string GetOrderEmailTemplate(Order order, bool isCustomer)
    {
        var statusColor = order.Status switch
        {
            OrderStatus.Completed => "green",
            OrderStatus.Canceled => "red",
            OrderStatus.InProgress => "blue",
            _ => "gray"
        };

        var greeting = isCustomer ? $"Шановний {order.Customer.Username}," : "Шановний працівнику,";
        var content = isCustomer
            ? $"Ваше замовлення #{order.Id} оновлено. Статус: <strong style='color: {statusColor};'>{order.Status}</strong>.<br>Опис: {order.Description}<br>Початок: {order.StartDateUtc}<br>Кінець: {order.EndDateUtc}"
            : $"Замовлення #{order.Id} оновлено. Статус: <strong style='color: {statusColor};'>{order.Status}</strong>.<br>Потрібні дії: ..."; // Адаптуйте для worker

        return $@"
        <!DOCTYPE html>
        <html>
        <head>
            <style>
                body {{ font-family: Arial, sans-serif; background-color: #f4f4f4; padding: 20px; }}
                .container {{ max-width: 600px; margin: 0 auto; background: white; padding: 20px; border-radius: 8px; box-shadow: 0 0 10px rgba(0,0,0,0.1); }}
                .header {{ background: #007bff; color: white; padding: 10px; text-align: center; border-radius: 8px 8px 0 0; }}
                .content {{ padding: 20px; }}
                .footer {{ text-align: center; font-size: 12px; color: gray; }}
            </style>
        </head>
        <body>
            <div class='container'>
                <div class='header'>
                    <h2>Оновлення Замовлення</h2>
                </div>
                <div class='content'>
                    <p>{greeting}</p>
                    <p>{content}</p>
                    <table style='width:100%; border-collapse: collapse;'>
                        <tr><th style='border:1px solid #ddd; padding:8px;'>Контакт</th><td style='border:1px solid #ddd; padding:8px;'>{order.Customer.Telephone}</td></tr>
                    </table>
                </div>
                <div class='footer'>
                    <p>З повагою, Ваша Компанія © 2025</p>
                </div>
            </div>
        </body>
        </html>";
    }

    public static string GetOperationEmailTemplate(Operation operation)
    {
        return $@"
        <!DOCTYPE html>
        <html>
        <head>
            <style>
                body {{ font-family: Arial, sans-serif; background-color: #f4f4f4; padding: 20px; }}
                .container {{ max-width: 600px; margin: 0 auto; background: white; padding: 20px; border-radius: 8px; box-shadow: 0 0 10px rgba(0,0,0,0.1); }}
                .header {{ background: #28a745; color: white; padding: 10px; text-align: center; border-radius: 8px 8px 0 0; }}
                .content {{ padding: 20px; }}
                .footer {{ text-align: center; font-size: 12px; color: gray; }}
            </style>
        </head>
        <body>
            <div class='container'>
                <div class='header'>
                    <h2>Оновлення Операції</h2>
                </div>
                <div class='content'>
                    <p>Шановний {operation.Employee.Username},</p>
                    <p>Операція #{operation.Id} в замовленні #{operation.Order.Id} оновлена.<br>Опис: {operation.Description}<br>Початок: {operation.StartDateUtc}<br>Витрачений час: {operation.TimeSpent} годин.</p>
                    <table style='width:100%; border-collapse: collapse;'>
                        <tr><th style='border:1px solid #ddd; padding:8px;'>Статус Замовлення</th><td style='border:1px solid #ddd; padding:8px;'>{operation.Order.Status}</td></tr>
                        <tr><th style='border:1px solid #ddd; padding:8px;'>Клієнт</th><td style='border:1px solid #ddd; padding:8px;'>{operation.Order.Customer.Username} ({operation.Order.Customer.Email})</td></tr>
                    </table>
                </div>
                <div class='footer'>
                    <p>З повагою, Ваша Компанія © 2025</p>
                </div>
            </div>
        </body>
        </html>";
    }
}