-- Ejerce (sub-entidad): digito BCD con habilitacion de entrada y acarreo de salida, instanciado 4 veces por hi_bcd_counter4.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity hi_bcd_digit is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    en    : in  std_logic;
    digit : out std_logic_vector(3 downto 0);
    carry : out std_logic
  );
end entity hi_bcd_digit;

architecture rtl of hi_bcd_digit is
  signal d : unsigned(3 downto 0) := (others => '0');
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        d <= (others => '0');
      elsif en = '1' then
        if d = 9 then
          d <= (others => '0');
        else
          d <= d + 1;
        end if;
      end if;
    end if;
  end process;

  digit <= std_logic_vector(d);
  carry <= '1' when en = '1' and d = 9 else '0';
end architecture rtl;
